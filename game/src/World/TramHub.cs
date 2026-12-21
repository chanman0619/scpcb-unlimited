using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Annex;
using ScpcbD.Sim.Map;
using T = ScpcbD.Sim.Map.TramHubSpecs;

namespace ScpcbD.World;

/// <summary>
/// Builds a tram hub's hall (user design 2026-12-12; the tram itself 2026-12-17: World/TramNetwork.cs) as the room
/// prototype of the hub's first cell (quadrant 0, the north-west one); the other three cells' prototypes are empty
/// (there is no per-room culling, so one node can hold the whole 32 x 32 m hall).
///
/// Built in the canonical frame (TramHubSpecs: hub-local metres, origin at the hub's middle, track along the south
/// wall, -z) and turned to the real one. The platform at floor level; the trench along the south wall, 1.2 m down,
/// with rails, sleepers and a parked car; a barrier at the platform edge nobody can climb; a boarding console at the
/// edge; a power room in the north-east corner (the tram runs only with its lever up); a kiosk in the north-west
/// corner; benches and crates. Each door edge gets a doorway in the wall; an annex room's edge gets a vestibule 3 m
/// deep in front of it holding the heavy containment door (the generator insets that door 1.5 units).
/// Matte CB textures; no coplanar faces (things standing on things are 2+ mm apart).
/// </summary>
public static class TramHub
{
    const float I = T.Inner, Pit = T.TrackDepth, H = 7f, MouthZ = -12.0f;
    public static Vector3 G(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    public static Node3D Build(string name)
    {
        var root = new Node3D { Name = name };
        var (zone, track, edges, q) = T.Parse(name);
        root.AddChild(new Node3D { Name = "Entities" });
        if (q != 0) return root;   // the whole hall hangs off the first cell

        var hall = new Node3D { Name = "TramHall", Position = new Vector3(8, 0, -8), Rotation = new Vector3(0, T.Yaw(track), 0) };
        root.AddChild(hall);
        var kit = new AnnexKit(hall) { Cage = zone == 1 };
        var (floor, wall, ceil) = zone switch
        {
            1 => (AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("concretewall.jpg"), AnnexKit.Mat("metal3.jpg")),
            2 => (AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("officewall.jpg", new Color(0.86f, 0.84f, 0.8f)), AnnexKit.Mat("ceiling.jpg")),
            _ => (AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg")),
        };
        var ballast = AnnexKit.Mat("gravel.jpg", new Color(0.55f, 0.53f, 0.5f));
        var steel = AnnexMesh.Solid(new Color(0.32f, 0.33f, 0.35f), 0.45f, 0.6f);
        var dark = AnnexMesh.Solid(new Color(0.07f, 0.07f, 0.08f), 0.9f);

        // ---- the shell: floor 1.2 m down (the trench's; under the platform it's never seen), walls, ceiling
        var open = new AnnexKit.Openings();
        for (int e = 0; e < 8; e++)
        {
            char kind = edges[e];
            if (kind == 'W') continue;
            int c = T.Canonical(e, track);
            var (at, _) = T.CanonicalEdge(c);
            int side = (c / 2) switch { 0 => 2, 1 => 1, 2 => 0, _ => 3 };
            float along = c / 2 is 0 or 2 ? at.X : at.Y;
            open.Gap(side, along, Annex.Annex.DoorHoleW, Pit, Pit + Annex.Annex.DoorHoleH);
        }
        kit.Room(-I, -I, I, I, -Pit, H + Pit, ballast, wall, ceil, open, floorTile: 3f);
        // a CB door's halves slide sideways into a thick wall; the hall's wall is one face, so they stuck out into the hall
        // (user 2026-12-18): a solid block 0.5 m deep beside and over every plain doorway, as deep as CB's own. Built from
        // wall quads running the same way as the hall wall (absolute UVs: the texture carries straight on), and cut off
        // flush at the platform edge, never hanging out over the trench (user 2026-12-18)
        for (int e = 0; e < 8; e++)
        {
            if (edges[e] != 'D') continue;
            var (at2, in2) = T.CanonicalEdge(T.Canonical(e, track));
            var inw = new Vector3(in2.X, 0, in2.Y);
            var dir = new Vector3(inw.Z, 0, -inw.X);   // the hall wall's own direction on this side (Room's clockwise walk)
            var outN = -inw;
            const float depth = 0.5f, sideW = 2.0f, blockH = 3.3f;
            float half = Annex.Annex.DoorHoleW / 2, doorH = Annex.Annex.DoorHoleH;
            var c = new Vector3(at2.X, 0, at2.Y) + inw * (16f - I + depth);   // the block's face, opposite the doorway
            if (c.Z < T.PlatformEdgeZ) continue;   // a doorway over the trench: nothing to stand in front of
            float s0 = -(half + sideW), s1 = half + sideW;
            if (Mathf.Abs(dir.Z) > 0.5f)
            {
                // the side walls: the stretch south of the platform edge is cut away
                float lim = (T.PlatformEdgeZ - c.Z) / dir.Z;
                if (dir.Z > 0) s0 = Mathf.Max(s0, lim); else s1 = Mathf.Min(s1, lim);
            }
            var a = c + dir * s0; var b = c + dir * s1;
            kit.Wall(a, b, blockH, wall, new[] { new AnnexKit.Hole(-half - s0, 2 * half, 0, doorH) }, depth);
            var up = Vector3.Up;
            kit.Quad(a + outN * depth, a, a + up * blockH, a + outN * depth + up * blockH, wall);   // the ends
            kit.Quad(b, b + outN * depth, b + outN * depth + up * blockH, b + up * blockH, wall);
            kit.Quad(a + up * blockH, b + up * blockH, b + outN * depth + up * blockH, a + outN * depth + up * blockH, wall);   // the top
        }

        // ---- the platform: everything north of the edge, at floor level
        float edgeZ = T.PlatformEdgeZ;
        kit.Slab(-I, edgeZ, I, I, 0, floor, true, 2f);
        Dress(kit, edges, track, zone, edgeZ);
        kit.Wall(new Vector3(I, -Pit, edgeZ), new Vector3(-I, -Pit, edgeZ), Pit - 0.004f, AnnexKit.Mat("concretewall.jpg", new Color(0.7f, 0.7f, 0.68f)), null, 0.25f);
        // the edge's yellow line and a lip over the trench
        kit.Box(new Vector3(0, 0.006f, edgeZ + 0.3f), new Vector3(2 * I - 0.02f, 0.008f, 0.32f), AnnexMesh.Solid(new Color(0.85f, 0.7f, 0.1f), 0.7f), collide: false);
        // a heavy door on a side wall's track half (canonical edge 3 east, 6 west): its vestibule stands over the trench's end,
        // so the line stops short at a buffer there instead of running into a tunnel, and the barrier stops at the block
        bool endE = false, endW = false;
        for (int e = 0; e < 8; e++) if (edges[e] == 'H') { int c = T.Canonical(e, track); endE |= c == 3; endW |= c == 6; }
        float bx0 = endW ? -I + 3.3f : -I, bx1 = endE ? I - 3.3f : I, bmid = (bx0 + bx1) / 2, blen = bx1 - bx0;
        // the barrier: posts, two rails, and an invisible wall 2 m high so nobody climbs over onto the track
        float bz = edgeZ + 0.12f;
        for (float x = bx0 + 0.4f; x <= bx1 - 0.3f; x += 2.2f)
            kit.Box(new Vector3(x, 0.56f, bz), new Vector3(0.07f, 1.12f, 0.07f), steel, collide: false);
        kit.Box(new Vector3(bmid, 1.1f, bz), new Vector3(blen - 0.6f, 0.06f, 0.06f), AnnexMesh.Solid(new Color(0.8f, 0.62f, 0.1f), 0.5f, 0.3f), collide: false);
        kit.Box(new Vector3(bmid, 0.58f, bz), new Vector3(blen - 0.6f, 0.045f, 0.045f), steel, collide: false);
        kit.Collider(new Vector3(bmid, 1.0f, bz), new Vector3(blen, 2.0f, 0.12f));

        // ---- the track: sleepers, two rails, the dark tunnel mouths at each end
        float tz = T.TrackMidZ, floorY = -Pit;
        for (float x = -I + 0.5f; x < I - 0.3f; x += 0.9f)
            kit.Box(new Vector3(x, floorY + 0.065f, tz), new Vector3(0.24f, 0.12f, 2.4f), AnnexKit.Mat("wood.jpg", new Color(0.42f, 0.34f, 0.26f)), collide: false);
        foreach (float s in new[] { -0.72f, 0.72f })
        {
            kit.Box(new Vector3(0, floorY + 0.192f, tz + s), new Vector3(2 * I - 0.04f, 0.13f, 0.07f), steel, collide: false);
            kit.Box(new Vector3(0, floorY + 0.267f, tz + s), new Vector3(2 * I - 0.04f, 0.025f, 0.11f), AnnexMesh.Solid(new Color(0.55f, 0.55f, 0.56f), 0.3f, 0.8f), collide: false);
        }
        foreach (float sx in new[] { -1f, 1f })
        {
            if (sx > 0 ? endE : endW)
            {
                // the buffer stop in front of the vestibule block
                float bx = sx * (I - 3.3f - 0.35f);
                kit.Box(new Vector3(bx, floorY + 0.55f, tz), new Vector3(0.5f, 1.1f, 2.2f), AnnexMesh.Solid(new Color(0.7f, 0.12f, 0.1f), 0.6f, 0.2f), collide: false);
                kit.Box(new Vector3(bx - sx * 0.27f, floorY + 0.85f, tz), new Vector3(0.04f, 0.18f, 2.0f), AnnexMesh.Solid(new Color(0.9f, 0.9f, 0.85f), 0.6f), collide: false);
                continue;
            }
            // a portal frame round a black opening: the line runs on into the dark
            float wx = sx * (I - 0.01f);
            var mouth = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(4.4f, 4.6f) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = Colors.Black, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
                Position = new Vector3(wx, floorY + 2.3f, MouthZ), Rotation = new Vector3(0, -sx * Mathf.Pi / 2, 0) };
            hall.AddChild(mouth);
            var frame = AnnexKit.Mat("concretewall.jpg", new Color(0.55f, 0.55f, 0.55f));
            kit.Box(new Vector3(sx * (I - 0.15f), floorY + 4.85f, MouthZ), new Vector3(0.28f, 0.5f, 5.0f), frame, collide: false);
            foreach (float s in new[] { -1f, 1f })
                kit.Box(new Vector3(sx * (I - 0.15f), floorY + 2.3f, MouthZ + s * 2.35f), new Vector3(0.28f, 4.6f, 0.3f), frame, collide: false);
        }

        // ---- the parked car, its doors to the platform
        Car(kit, hall, zone);

        // ---- the boarding console at the platform edge (the network wires its buttons)
        var ca = G(T.ConsoleAt);
        kit.Box(ca + new Vector3(0, 0.5f, 0), new Vector3(1.3f, 1.0f, 0.45f), AnnexMesh.Solid(new Color(0.22f, 0.23f, 0.25f), 0.6f, 0.4f));


        // ---- the power room (north-east corner): open doorway on its west side, the breaker lever on its east wall
        var pm = G(T.PowerRoomMin);
        float ph = 3.0f;
        var pwall = AnnexKit.Mat("concretewall.jpg", new Color(0.8f, 0.8f, 0.78f));
        // its two inner walls (the hall's own walls are its other two), the doorway in the west one
        // solid 0.2 m walls (boxes: lit right from both sides): the west one round a doorway 1.1 m wide at z 14.6
        const float dz0 = 14.05f, dz1 = 15.15f, dh = 2.3f;
        kit.Box(new Vector3(pm.X - 0.1f, ph / 2, (pm.Z - 0.2f + dz0) / 2), new Vector3(0.2f, ph, dz0 - pm.Z + 0.2f), pwall);
        kit.Box(new Vector3(pm.X - 0.1f, ph / 2, (dz1 + I) / 2), new Vector3(0.2f, ph, I - dz1), pwall);
        kit.Box(new Vector3(pm.X - 0.1f, (dh + ph) / 2, (dz0 + dz1) / 2), new Vector3(0.2f, ph - dh, dz1 - dz0), pwall);
        kit.Box(new Vector3((pm.X + I) / 2, ph / 2, pm.Z - 0.1f), new Vector3(I - pm.X, ph, 0.2f), pwall);
        kit.Box(new Vector3((pm.X + I) / 2 - 0.1f, ph + 0.05f, (pm.Z + I) / 2 - 0.1f), new Vector3(I - pm.X + 0.2f, 0.1f, I - pm.Z + 0.2f), pwall);
        kit.Plate("TRAM POWER", new Vector3(pm.X - 0.2f - 0.006f, 2.62f, 14.6f), -90, 1.1f, AnnexPlates.Style.Hazard);
        // inside: a switchgear cabinet and a transformer
        kit.Box(new Vector3(I - 0.35f, 1.0f, pm.Z + 0.75f), new Vector3(0.6f, 2.0f, 1.1f), AnnexKit.Mat("controlpanel.jpg", new Color(0.85f, 0.88f, 0.85f)));
        kit.Box(new Vector3(I - 0.85f, 0.7f, I - 0.6f), new Vector3(1.4f, 1.4f, 1.0f), AnnexKit.Mat("metalpanels2.jpg", new Color(0.6f, 0.62f, 0.6f)));
        kit.Box(new Vector3(I - 0.85f, 1.42f, I - 0.6f), new Vector3(1.0f, 0.04f, 0.6f), AnnexMesh.Solid(new Color(0.85f, 0.7f, 0.1f), 0.6f), collide: false);   // hazard lid
        kit.Prop(@"GFX\map\Props\ElecBox.x", new Vector3(pm.X + 0.9f, 1.5f, I - 0.03f), 180, 1f, collide: false);
        kit.Plate("DANGER - HIGH VOLTAGE", new Vector3(I - 0.85f, 1.1f, I - 1.106f), 0, 0.9f, AnnexPlates.Style.Danger);
        // pointing the way to the power room's doorway (east, the reader's left facing the north wall: ">>" pointed away
        // from it - user 2026-12-19). With a heavy door on the north wall's east half the wall there is inside its block
        // (the sign sat over the annex door's own signs): on the block's face beside the walkway instead
        bool neHeavy = Enumerable.Range(0, 8).Any(e => edges[e] == 'H' && T.Canonical(e, track) == 1);
        if (!neHeavy) kit.Plate("<<  TRAM POWER", new Vector3(8.6f, 2.7f, I - 0.03f), 180, 1.6f, AnnexPlates.Style.Hazard);
        else kit.Plate("<< POWER", new Vector3(10.4f, 2.4f, I - 3.3f - 0.006f), 180, 0.9f, AnnexPlates.Style.Hazard);
        kit.Box(new Vector3(I - 0.06f, 1.3f, 14.1f), new Vector3(0.08f, 0.7f, 0.5f), AnnexMesh.Solid(new Color(0.55f, 0.5f, 0.2f), 0.6f, 0.3f), collide: false);   // the lever's backplate

        // ---- the kiosk (north-west corner): a counter and a shelf behind
        kit.Box(new Vector3(-14.2f, 0.5f, 13.1f), new Vector3(2.8f, 1.0f, 0.55f), AnnexKit.Mat("wood.jpg", new Color(0.55f, 0.45f, 0.35f)));
        kit.Box(new Vector3(-14.2f, 1.0f, 15.6f), new Vector3(2.8f, 2.0f, 0.5f), AnnexMesh.Solid(new Color(0.35f, 0.3f, 0.26f), 0.8f));
        kit.Plate("INFORMATION", new Vector3(-14.2f, 2.6f, I - 0.03f), 180, 1.6f, AnnexPlates.Style.Black);
        kit.Prop(@"GFX\map\Props\monitor.x", new Vector3(-14.6f, 1.004f, 13.05f), 0, 1f, collide: false);
        kit.Prop(@"GFX\map\Props\keyboard.x", new Vector3(-13.7f, 1.004f, 13.0f), 0, 1f, collide: false);

        // ---- benches down the middle of the platform, crates by the west wall, two columns
        foreach (float x in new[] { -10.5f, -4.5f, 4.5f, 10.5f }) Bench(kit, new Vector3(x, 0, -4.8f));
        // CB's own crates (user 2026-12-18: "make the textures look like they fit"), collision as their boxes
        kit.Prop(@"GFX\map\Props\crate1.x", new Vector3(-14.8f, 0.004f, -0.7f), 90, 1f, collide: false);
        kit.Prop(@"GFX\map\Props\crate2.x", new Vector3(-14.6f, 0.004f, 0.9f), 0, 1f, collide: false);
        // one box per crate, as tall as the crate (crate1 1.01 x 0.64 x 0.71 m turned 90, crate2 0.87 x 0.24 x 0.47 m):
        // the old 1 m box over both swallowed the loot laid on their lids, which fell through to the floor inside them
        kit.Collider(new Vector3(-14.8f, 0.32f, -0.7f), new Vector3(0.72f, 0.64f, 1.02f));
        kit.Collider(new Vector3(-14.6f, 0.12f, 0.9f), new Vector3(0.88f, 0.24f, 0.48f));
        // the columns: concrete with a steel foot and head
        var colMat = AnnexKit.Mat("concretewall.jpg", new Color(0.78f, 0.78f, 0.76f));
        foreach (float x in new[] { -7f, 7f })
        {
            kit.Box(new Vector3(x, H / 2, 2f), new Vector3(0.7f, H - 0.004f, 0.7f), colMat);
            kit.Box(new Vector3(x, 0.2f, 2f), new Vector3(0.8f, 0.4f, 0.8f), AnnexKit.Mat("metalpanels.jpg", new Color(0.55f, 0.55f, 0.55f)), collide: false);
            kit.Box(new Vector3(x, H - 0.35f, 2f), new Vector3(0.84f, 0.3f, 0.84f), AnnexKit.Mat("metalpanels.jpg", new Color(0.55f, 0.55f, 0.55f)), collide: false);
            kit.Plate(zone switch { 1 => "HCZ", 2 => "EZ", _ => "LCZ" } + " TRAM", new Vector3(x, 2.4f, 2f + 0.356f), 180, 0.62f, AnnexPlates.Style.Black);
            kit.Plate(zone switch { 1 => "HCZ", 2 => "EZ", _ => "LCZ" } + " TRAM", new Vector3(x, 2.4f, 2f - 0.356f), 0, 0.62f, AnnexPlates.Style.Black);
        }

        // ---- the heavy-door vestibules: a block 3 m deep before each annex room's doorway, the door in its face
        for (int e = 0; e < 8; e++)
        {
            if (edges[e] != 'H') continue;
            int ce = T.Canonical(e, track);
            var (at, inward) = T.CanonicalEdge(ce);
            // the north wall's east half: its block stood 0.2 m from the power room's doorway, and with the east wall's
            // north half heavy too the room was sealed in (user report 2026-12-18) - cut back to leave a 1.4 m walkway
            Vestibule(kit, at, inward, wall, ceil, ce is 3 or 6 ? Pit : 0, ce == 1 ? 1.3f : 0, ce == 1 ? H - 0.02f : 3.2f);   // ce 1: a shutter door (MapGenerator.TramHubDoors)
            if (ce is 3 or 6)   // the passage's floor where it crosses the trench's edge
            {
                float sx = ce == 3 ? 1 : -1;
                kit.Slab(sx > 0 ? I - 3.3f : -I, -8f - 1.9f, sx > 0 ? I : -I + 3.3f, edgeZ, 0, floor, true, 2f);
            }
        }

        // ---- signs, lights
        string zn = zone switch { 1 => "HEAVY CONTAINMENT ZONE", 2 => "ENTRANCE ZONE", _ => "LIGHT CONTAINMENT ZONE" };
        kit.Plate("TRAM STATION - " + zn, new Vector3(0, 3.9f, I - 0.03f), 180, 6.0f, AnnexPlates.Style.Black);
        kit.Plate("PLATFORM 1  -  FACILITY TRAM LINE", new Vector3(0, 4.4f, -I + 0.03f), 0, 6.4f, AnnexPlates.Style.Black);
        kit.Plate("MIND THE GAP", new Vector3(0, 0.84f, bz + 0.05f), 0, 1.4f, AnnexPlates.Style.Hazard);
        kit.Plate("KEEP BEHIND THE BARRIER", new Vector3(7f, 0.84f, bz + 0.05f), 0, 1.8f, AnnexPlates.Style.Hazard);
        kit.Plate("KEEP BEHIND THE BARRIER", new Vector3(-7f, 0.84f, bz + 0.05f), 0, 1.8f, AnnexPlates.Style.Hazard);
        var lamp = zone == 1 ? new Color(0.95f, 0.97f, 1f) : new Color(1f, 0.96f, 0.9f);
        int li = 0;
        foreach (var p in new[] { new Vector3(-9, H - 0.15f, 8), new Vector3(9, H - 0.15f, 8), new Vector3(-9, H - 0.15f, -3), new Vector3(9, H - 0.15f, -3), new Vector3(0, H - 0.15f, 2.5f),
                                  new Vector3(-8, H - 0.15f, T.TrackMidZ), new Vector3(8, H - 0.15f, T.TrackMidZ) })
            kit.Light(p, lamp, 3.6f, 24).Name = $"Omni_{li++}";
        // lower wall lamps over the platform (the 7 m ceiling's lamps alone left the floor dim)
        // (only where no heavy-door block can stand: the side walls' middles, the north wall's middle stretch)
        foreach (var (p, alongZ) in new[] { (new Vector3(-I + 0.4f, 3.6f, 0), true), (new Vector3(I - 0.4f, 3.6f, 0), true), (new Vector3(-2.6f, 3.6f, I - 0.4f), false), (new Vector3(2.6f, 3.6f, I - 0.4f), false) })
        {
            kit.Light(p, lamp, 1.6f, 11, fixture: false).Name = $"Omni_{li++}";
            var wallOff = alongZ ? new Vector3(p.X > 0 ? 0.32f : -0.32f, 0.12f, 0) : new Vector3(0, 0.12f, 0.32f);
            kit.Box(p + wallOff, alongZ ? new Vector3(0.14f, 0.12f, 0.9f) : new Vector3(0.9f, 0.12f, 0.14f), AnnexMesh.Solid(new Color(1f, 0.97f, 0.9f), 0.4f, 0f, 1.5f), collide: false);
        }
        kit.Light(new Vector3((pm.X + I) / 2, ph - 0.15f, (pm.Z + I) / 2), lamp, 0.7f, 5).Name = $"Omni_{li++}";
        StorageRooms.Merge(hall);
        // load time (user 2026-12-19): the hall's ~2,000 static pieces as one mesh instance per parent (the network finds
        // its lights and labels by type, never a mesh)
        ScpcbD.Annex.AnnexMesh.MergeLeaves(hall, ScpcbD.Annex.AnnexMesh.AutoNamed);
        return root;
    }

    static void Bench(AnnexKit kit, Vector3 at)
    {
        var wood = AnnexKit.Mat("wood.jpg", new Color(0.6f, 0.48f, 0.36f));
        var leg = AnnexMesh.Solid(new Color(0.25f, 0.25f, 0.27f), 0.5f, 0.6f);
        kit.Box(at + new Vector3(0, 0.43f, 0), new Vector3(2.0f, 0.05f, 0.45f), wood, collide: false);
        kit.Box(at + new Vector3(0, 0.75f, 0.24f), new Vector3(2.0f, 0.4f, 0.04f), wood, collide: false);
        foreach (float x in new[] { -0.85f, 0.85f })
            kit.Box(at + new Vector3(x, 0.2f, 0.02f), new Vector3(0.06f, 0.4f, 0.5f), leg, collide: false);
        // the seat and the backrest apart: one 0.9 m box round the whole bench held the loot laid on the seat inside it,
        // and it fell through to the floor under the bench (user report 2026-12-21)
        kit.Collider(at + new Vector3(0, 0.2275f, 0.02f), new Vector3(2.0f, 0.455f, 0.5f));
        kit.Collider(at + new Vector3(0, 0.7f, 0.24f), new Vector3(2.0f, 0.5f, 0.06f));
    }

    /// <summary>The hall's dressing (user 2026-12-18: "model the room more", textures that fit CB): a steel-panel dado with a
    /// trim rail round the platform walls (broken at the doorways and the heavy-door blocks), ceiling beams, pipes along
    /// the north wall on brackets, a cable tray down the trench wall.</summary>
    static void Dress(AnnexKit kit, string edges, int track, int zone, float edgeZ)
    {
        var panel = AnnexKit.Mat("metalpanels.jpg", zone == 1 ? new Color(0.62f, 0.62f, 0.6f) : new Color(0.82f, 0.82f, 0.8f));
        var trim = AnnexMesh.Solid(zone switch { 1 => new Color(0.55f, 0.28f, 0.1f), 2 => new Color(0.15f, 0.3f, 0.5f), _ => new Color(0.65f, 0.52f, 0.12f) }, 0.6f, 0.3f);
        var beam = AnnexKit.Mat("metal3.jpg", new Color(0.7f, 0.7f, 0.7f));
        // the gaps per canonical side (0 N, 1 E, 2 S, 3 W): doorways, and the heavy doors' blocks
        var gaps = new List<(float a, float b)>[4] { new(), new(), new(), new() };
        for (int e = 0; e < 8; e++)
        {
            if (edges[e] == 'W') continue;
            int c = T.Canonical(e, track);
            var (at, _) = T.CanonicalEdge(c);
            int side = c / 2;
            float along = side is 0 or 2 ? at.X : at.Y;
            float half = edges[e] == 'H' ? 4.3f : Annex.Annex.DoorHoleW / 2 + 0.3f;
            gaps[side].Add((along - half, along + half));
        }
        void Run(int side, float from, float to, System.Func<float, float, (Vector3 c, Vector3 size)> piece)
        {
            var cuts = gaps[side].OrderBy(g => g.a).ToList();
            float s0 = from;
            foreach (var (a, b) in cuts.Append((to, to)))
            {
                float e0 = Mathf.Min(a, to);
                if (e0 - s0 > 0.3f) { var (c, size) = piece(s0, e0); kit.Box(c, size, panel, 1.5f, collide: false); var tc = c; tc.Y = 1.3f; var ts = size; ts.Y = 0.08f; ts.X = ts.X > 0.2f ? ts.X : 0.1f; ts.Z = ts.Z > 0.2f ? ts.Z : 0.1f; kit.Box(tc, ts, trim, collide: false); }
                s0 = Mathf.Max(s0, b);
            }
        }
        const float d = 0.035f, t = 0.05f, ph = 1.26f;
        // north wall (the power room's corner left out), east and west walls north of the platform edge
        Run(0, -I + 0.05f, 12.2f, (a, b) => (new Vector3((a + b) / 2, ph / 2, I - d), new Vector3(b - a, ph, t)));
        Run(1, edgeZ + 0.05f, 12.2f, (a, b) => (new Vector3(I - d, ph / 2, (a + b) / 2), new Vector3(t, ph, b - a)));
        Run(3, edgeZ + 0.05f, I - 0.05f, (a, b) => (new Vector3(-I + d, ph / 2, (a + b) / 2), new Vector3(t, ph, b - a)));
        // ceiling beams across the hall, clear of the lamps (x 0, +-8, +-9)
        foreach (float x in new[] { -12.6f, -4.3f, 4.3f, 12.6f })
            kit.Box(new Vector3(x, H - 0.23f, 0), new Vector3(0.32f, 0.44f, 2 * I - 0.02f), beam, collide: false);
        // pipes along the north wall on brackets
        var pipe = AnnexKit.Mat("Pipes.jpg");
        foreach (var (y, r) in new[] { (5.3f, 0.14f), (5.75f, 0.09f) })
        {
            var p = kit.Cylinder(new Vector3(0, y, I - 0.32f), r, 2 * I - 0.1f, pipe, collide: false);
            p.Rotation = new Vector3(0, 0, Mathf.Pi / 2);
        }
        for (float x = -I + 2f; x < I - 1f; x += 4f)
            kit.Box(new Vector3(x, 5.5f, I - 0.2f), new Vector3(0.08f, 0.7f, 0.36f), beam, collide: false);
        // the trench: a cable tray on the far wall
        kit.Box(new Vector3(0, -Pit + 0.75f, -I + 0.2f), new Vector3(2 * I - 0.2f, 0.06f, 0.3f), beam, collide: false);
        kit.Box(new Vector3(0, -Pit + 0.82f, -I + 0.2f), new Vector3(2 * I - 0.2f, 0.1f, 0.22f), AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.09f), 0.8f), collide: false);
    }

    static void Car(AnnexKit kit, Node3D hall, int zone)
    {
        CarV2(kit, hall, zone);
    }

    /// <summary>The parked car, modelled further (user 2026-12-18): a steel-panel body in the zone's livery band, sloped cab ends
    /// with head and tail lights, round wheels on the bogies, equipment boxes underneath, roof units and a pantograph, rubber
    /// seals round the doors, a fleet number. The destination boards stay Label3Ds named for TramNetwork ("NOT IN SERVICE").</summary>
    static void CarV2(AnnexKit kit, Node3D hall, int zone)
    {
        float tz = T.TrackMidZ, y0 = -Pit + 0.32f, L = T.CarHalfL;
        var body = AnnexKit.Mat("metalpanels.jpg", new Color(0.86f, 0.86f, 0.84f));
        var roofM = AnnexKit.Mat("metal3.jpg", new Color(0.62f, 0.62f, 0.62f));
        var bandC = zone switch { 1 => new Color(0.75f, 0.32f, 0.1f), 2 => new Color(0.15f, 0.35f, 0.6f), _ => new Color(0.75f, 0.6f, 0.1f) };
        var band = AnnexMesh.Solid(bandC, 0.5f, 0.3f);
        var glass = AnnexMesh.Solid(new Color(0.2f, 0.23f, 0.22f), 0.15f, 0.2f, 0.25f);   // a dim lit interior behind it
        var under = AnnexKit.Mat("dirtymetal.jpg", new Color(0.35f, 0.35f, 0.36f));
        var rubber = AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.05f), 0.9f);
        var steel = AnnexMesh.Solid(new Color(0.3f, 0.3f, 0.32f), 0.45f, 0.6f);
        MeshInstance3D Piece(Vector3 at, Vector3 size, Material m, Vector3 rot)
        {
            var mi = new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = m, Position = at, Rotation = rot };
            hall.AddChild(mi); return mi;
        }
        // bogies: frames, round wheels (axles across the track), springs
        foreach (float x in new[] { -L + 1.8f, L - 1.8f })
        {
            kit.Box(new Vector3(x, y0 + 0.08f, tz), new Vector3(2.3f, 0.32f, 1.7f), under, collide: false);
            foreach (float s in new[] { -0.72f, 0.72f })
                foreach (float dx in new[] { -0.7f, 0.7f })
                {
                    var w = kit.Cylinder(new Vector3(x + dx, -Pit + 0.282f + 0.33f, tz + s), 0.33f, 0.1f, steel, collide: false);
                    w.Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
                    var hub = kit.Cylinder(new Vector3(x + dx, -Pit + 0.282f + 0.33f, tz + s * 1.06f), 0.1f, 0.06f, rubber, collide: false);
                    hub.Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
                }
            foreach (float s in new[] { -0.62f, 0.62f }) kit.Box(new Vector3(x, y0 + 0.3f, tz + s), new Vector3(0.5f, 0.18f, 0.18f), AnnexMesh.Solid(new Color(0.6f, 0.15f, 0.1f), 0.6f, 0.3f), collide: false);
        }
        // the underframe and equipment boxes between the bogies
        kit.Box(new Vector3(0, y0 + 0.38f, tz), new Vector3(2 * L - 0.3f, 0.2f, 2.5f), under, collide: false);
        foreach (float x in new[] { -1.6f, 0f, 1.6f }) kit.Box(new Vector3(x, y0 + 0.08f, tz), new Vector3(1.1f, 0.4f, 2.1f), under, collide: false);
        // the body: lower panels, the livery band, the window strip, the roof
        float b0 = y0 + 0.48f;
        kit.Box(new Vector3(0, b0 + 0.6f, tz), new Vector3(2 * L, 1.2f, 2.8f), body, 1.5f);
        // (every layer on the side stands at least 1 cm proud of the one behind it: the windows z-fought, user 2026-12-18)
        kit.Box(new Vector3(0, b0 + 1.35f, tz), new Vector3(2 * L + 0.01f, 0.3f, 2.81f), band, collide: false);
        kit.Box(new Vector3(0, b0 + 0.06f, tz), new Vector3(2 * L + 0.03f, 0.12f, 2.83f), rubber, collide: false);   // the skirt's rubber edge
        kit.Box(new Vector3(0, b0 + 2.05f, tz), new Vector3(2 * L, 1.1f, 2.8f), body, 1.5f);
        kit.Box(new Vector3(0, b0 + 2.68f, tz), new Vector3(2 * L - 0.1f, 0.16f, 2.7f), roofM, collide: false);
        // roof: two air-conditioning units, a pantograph frame
        foreach (float x in new[] { -L + 1.6f, L - 1.6f })
        {
            kit.Box(new Vector3(x, b0 + 2.96f, tz), new Vector3(1.8f, 0.4f, 1.6f), roofM, collide: false);
            for (float gx = -0.6f; gx <= 0.61f; gx += 0.3f) kit.Box(new Vector3(x + gx, b0 + 3.165f, tz), new Vector3(0.12f, 0.01f, 1.3f), rubber, collide: false);
        }
        kit.Box(new Vector3(0, b0 + 2.82f, tz), new Vector3(1.2f, 0.12f, 1.0f), steel, collide: false);
        Piece(new Vector3(-0.25f, b0 + 3.25f, tz), new Vector3(0.06f, 0.9f, 0.06f), steel, new Vector3(0, 0, -0.9f));
        Piece(new Vector3(0.25f, b0 + 3.25f, tz), new Vector3(0.06f, 0.9f, 0.06f), steel, new Vector3(0, 0, 0.9f));
        Piece(new Vector3(0, b0 + 3.56f, tz), new Vector3(0.1f, 0.05f, 1.6f), steel, Vector3.Zero);
        foreach (float side in new[] { -1f, 1f })
        {
            float F = tz + side * 1.4f;   // the body's face
            float Out(float d) => F + side * d;
            for (float x = -L + 1.0f; x <= L - 0.9f; x += 1.6f)
            {
                if (side > 0 && Mathf.Abs(x) < 1.4f) continue;
                kit.Box(new Vector3(x, b0 + 2.0f, Out(0.0075f)), new Vector3(1.28f, 0.83f, 0.015f), rubber, collide: false);   // the seal round it
                kit.Box(new Vector3(x, b0 + 2.0f, Out(0.03f)), new Vector3(1.2f, 0.75f, 0.01f), glass, collide: false);
            }
            if (side > 0)
            {
                foreach (float dx in new[] { -0.52f, 0.52f })
                {
                    kit.Box(new Vector3(dx, b0 + 1.3f, Out(0.0375f)), new Vector3(1.0f, 2.3f, 0.025f), AnnexKit.Mat("metalpanels.jpg", new Color(0.7f, 0.7f, 0.68f)), collide: false);
                    kit.Box(new Vector3(dx, b0 + 1.85f, Out(0.065f)), new Vector3(0.7f, 0.7f, 0.01f), glass, collide: false);
                    kit.Box(new Vector3(dx + (dx < 0 ? 0.42f : -0.42f), b0 + 1.2f, Out(0.085f)), new Vector3(0.04f, 0.5f, 0.03f), steel, collide: false);   // the handle
                }
                kit.Box(new Vector3(0, b0 + 1.3f, Out(0.0075f)), new Vector3(2.14f, 2.42f, 0.015f), rubber, collide: false);   // the doorway's seal
                kit.Box(new Vector3(0, b0 + 2.58f, Out(0.015f)), new Vector3(0.5f, 0.1f, 0.02f), AnnexMesh.Solid(new Color(0.2f, 0.9f, 0.3f), 0.5f, 0f, 0.6f), collide: false);   // the door lamp
            }
            hall.AddChild(new Label3D { Text = $"FT-{zone + 1}{(int)(tz * -3) % 10}", FontSize = 48, PixelSize = 0.004f, Modulate = bandC.Darkened(0.4f), OutlineSize = 0, Shaded = true,
                Position = new Vector3(L - 1.2f, b0 + 0.85f, Out(0.03f)), Rotation = new Vector3(0, side > 0 ? 0 : Mathf.Pi, 0) });
        }
        // the cab ends: a sloped windscreen above a nose, head and tail lights, the destination board, a coupler
        foreach (float sx in new[] { -1f, 1f })
        {
            kit.Box(new Vector3(sx * (L + 0.2f), b0 + 0.75f, tz), new Vector3(0.4f, 1.5f, 2.6f), body, 1.5f, collide: false);
            kit.Box(new Vector3(sx * (L + 0.21f), b0 + 1.35f, tz), new Vector3(0.44f, 0.3f, 2.64f), band, collide: false);   // 2 cm proud of the nose (z-fought at 2 mm)
            Piece(new Vector3(sx * (L + 0.18f), b0 + 2.0f, tz), new Vector3(0.05f, 1.05f, 2.3f), glass, new Vector3(0, 0, sx * 0.32f));
            Piece(new Vector3(sx * (L + 0.17f), b0 + 2.0f, tz), new Vector3(0.04f, 1.12f, 2.42f), rubber, new Vector3(0, 0, sx * 0.32f));
            foreach (float s in new[] { -0.95f, 0.95f })
            {
                kit.Box(new Vector3(sx * (L + 0.41f), b0 + 0.55f, tz + s), new Vector3(0.02f, 0.14f, 0.26f), AnnexMesh.Solid(new Color(1f, 0.95f, 0.8f), 0.4f, 0f, 1.2f), collide: false);
                kit.Box(new Vector3(sx * (L + 0.41f), b0 + 0.32f, tz + s), new Vector3(0.02f, 0.08f, 0.18f), AnnexMesh.Solid(new Color(0.85f, 0.08f, 0.05f), 0.4f, 0f, 0.8f), collide: false);
            }
            kit.Box(new Vector3(sx * (L + 0.55f), y0 + 0.35f, tz), new Vector3(0.3f, 0.2f, 0.25f), steel, collide: false);
            var lbl = new Label3D { Text = "NOT IN SERVICE", FontSize = 64, PixelSize = 0.004f, Modulate = new Color(1f, 0.6f, 0.15f), OutlineSize = 0, Shaded = false,
                Position = new Vector3(sx * (L + 0.03f), b0 + 2.62f, tz), Rotation = new Vector3(0, sx * Mathf.Pi / 2, 0) };
            hall.AddChild(lbl);
            kit.Box(new Vector3(sx * (L + 0.01f), b0 + 2.62f, tz), new Vector3(0.02f, 0.3f, 1.9f), rubber, collide: false);   // the board's black panel
        }
    }

    static void CarOld(AnnexKit kit, Node3D hall, int zone)
    {
        float tz = T.TrackMidZ, y0 = -Pit + 0.32f, L = T.CarHalfL;
        var body = AnnexMesh.Solid(new Color(0.78f, 0.78f, 0.76f), 0.55f, 0.3f);
        var band = AnnexMesh.Solid(zone switch { 1 => new Color(0.75f, 0.32f, 0.1f), 2 => new Color(0.15f, 0.35f, 0.6f), _ => new Color(0.75f, 0.6f, 0.1f) }, 0.5f, 0.3f);
        var glass = AnnexMesh.Solid(new Color(0.08f, 0.1f, 0.12f), 0.15f, 0.2f);
        var under = AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.8f, 0.4f);
        // bogies and the underframe
        foreach (float x in new[] { -L + 1.8f, L - 1.8f })
        {
            kit.Box(new Vector3(x, y0 + 0.05f, tz), new Vector3(2.2f, 0.45f, 1.9f), under, collide: false);
            foreach (float s in new[] { -0.72f, 0.72f }) foreach (float dx in new[] { -0.7f, 0.7f })
                kit.Box(new Vector3(x + dx, -Pit + 0.282f + 0.31f, tz + s), new Vector3(0.62f, 0.62f, 0.12f), steel(), collide: false);
        }
        kit.Box(new Vector3(0, y0 + 0.38f, tz), new Vector3(2 * L - 0.3f, 0.2f, 2.5f), under, collide: false);
        // the body: lower panels, the band, the window strip, the roof
        float b0 = y0 + 0.48f;
        kit.Box(new Vector3(0, b0 + 0.6f, tz), new Vector3(2 * L, 1.2f, 2.8f), body);
        kit.Box(new Vector3(0, b0 + 1.35f, tz), new Vector3(2 * L + 0.004f, 0.3f, 2.804f), band, collide: false);
        kit.Box(new Vector3(0, b0 + 2.05f, tz), new Vector3(2 * L, 1.1f, 2.8f), body);
        kit.Box(new Vector3(0, b0 + 2.75f, tz), new Vector3(2 * L - 0.2f, 0.3f, 2.6f), AnnexMesh.Solid(new Color(0.6f, 0.6f, 0.6f), 0.6f, 0.4f), collide: false);
        foreach (float side in new[] { -1f, 1f })
        {
            float fz = tz + side * 1.41f;
            // windows along each side, the doors in the middle of the platform side
            for (float x = -L + 1.0f; x <= L - 0.9f; x += 1.6f)
            {
                if (side > 0 && Mathf.Abs(x) < 1.4f) continue;
                kit.Box(new Vector3(x, b0 + 2.0f, fz), new Vector3(1.2f, 0.75f, 0.02f), glass, collide: false);
            }
            if (side > 0)
                foreach (float dx in new[] { -0.52f, 0.52f })
                {
                    kit.Box(new Vector3(dx, b0 + 1.3f, fz), new Vector3(1.0f, 2.3f, 0.025f), AnnexMesh.Solid(new Color(0.62f, 0.62f, 0.6f), 0.5f, 0.3f), collide: false);
                    kit.Box(new Vector3(dx, b0 + 1.85f, fz + 0.015f), new Vector3(0.7f, 0.7f, 0.01f), glass, collide: false);
                }
        }
        // the ends: windscreens and a destination board
        foreach (float sx in new[] { -1f, 1f })
        {
            kit.Box(new Vector3(sx * (L + 0.01f), b0 + 2.0f, tz), new Vector3(0.02f, 0.8f, 2.2f), glass, collide: false);
            var lbl = new Label3D { Text = "NOT IN SERVICE", FontSize = 64, PixelSize = 0.004f, Modulate = new Color(1f, 0.6f, 0.15f), OutlineSize = 0, Shaded = false,
                Position = new Vector3(sx * (L + 0.03f), b0 + 2.62f, tz), Rotation = new Vector3(0, sx * Mathf.Pi / 2, 0) };
            hall.AddChild(lbl);
        }
        static Material steel() => AnnexMesh.Solid(new Color(0.3f, 0.3f, 0.32f), 0.45f, 0.6f);
    }

    /// <summary>The block in front of an annex room's doorway (canonical edge middle 'at', inward normal 'inward'): a
    /// passage 3.8 m wide from the doorway in the hall wall to the heavy door, which stands in the block's face 3 m in
    /// (the generator's inset), its leaves sliding into the solid sides.</summary>
    static void Vestibule(AnnexKit kit, System.Numerics.Vector2 at2, System.Numerics.Vector2 in2, Material wall, Material ceil, float down = 0, float trimPlus = 0, float tall = 3.2f)
    {
        var at = new Vector3(at2.X, 0, at2.Y); var inward = new Vector3(in2.X, 0, in2.Y);
        var side = new Vector3(-inward.Z, 0, inward.X);
        const float depth = 3.0f + 0.3f, passHalf = 1.9f, blockHalf = 4.2f, doorH = 2.5f;
        float h = tall;   // a shutter door's block runs up to the ceiling: its leaves rise into it
        float wallFace = 16f - I;   // the hall wall's inner face is this far in from the edge
        float d0 = wallFace, d1 = depth;   // from the wall face to the block's front face
        float yaw = Mathf.RadToDeg(Mathf.Atan2(inward.X, inward.Z));
        foreach (float s in new[] { -1f, 1f })
        {
            float bh = s > 0 ? blockHalf - trimPlus : blockHalf;
            float mid = s * (passHalf + bh) / 2, wdt = bh - passHalf;
            kit.Box(at + inward * ((d0 + d1) / 2) + side * mid + Vector3.Up * ((h - down) / 2), new Vector3(wdt, h + down, d1 - d0), wall, yawDeg: yaw, aligned: true);
        }
        // over the passage: the lintel in the face, the passage ceiling
        kit.Box(at + inward * (d1 - 0.25f) + Vector3.Up * ((doorH + h) / 2), new Vector3(2 * passHalf, h - doorH, 0.5f), wall, yawDeg: yaw, aligned: true);
        kit.Box(at + inward * ((d0 + d1 - 0.5f) / 2) + Vector3.Up * (h - 0.1f), new Vector3(2 * passHalf, 0.2f, d1 - 0.5f - d0), ceil, collide: false, yawDeg: yaw);
        // the top of the block
        kit.Box(at + inward * ((d0 + d1) / 2) + side * (-trimPlus / 2) + Vector3.Up * (h + 0.05f), new Vector3(2 * blockHalf - trimPlus, 0.1f, d1 - d0), wall, collide: false, yawDeg: yaw, aligned: true);
        kit.Plate("CONTAINMENT - LEVEL 3", at + inward * (d1 + 0.006f) + Vector3.Up * 2.85f, yaw, 1.8f, AnnexPlates.Style.Danger);
    }
}
