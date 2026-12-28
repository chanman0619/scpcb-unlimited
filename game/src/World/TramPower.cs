using Godot;
using ScpcbD.Annex;
using T = ScpcbD.Sim.Map.TramHubSpecs;

namespace ScpcbD.World;

/// <summary>
/// A tram hub's power room (the hall's north-east corner, canonical frame; user 2026-12-28: "model the tram power rooms
/// more"). Outside it is built of the hall's own wall, with the hall's dado and trim carried round it, a steel door frame, a
/// louvre and conduits up to the ceiling. Inside: the main breaker's panel (the network puts the lever on it) with gauges,
/// lamps and fuses, a switchgear cubicle beside it, a finned transformer behind a guard rail in the corner, busbar trunking
/// joining the three, and a battery rack with a distribution board on the south wall.
/// What shows the station's power hangs under "PowerOn" and "PowerOff" (lamps, needles); TramNetwork.Apply shows one of them.
/// Those two hold primitive meshes only: MergeStatic lifts every ArrayMesh out to the hall's root.
/// </summary>
public static class TramPower
{
    public const string OnName = "PowerOn", OffName = "PowerOff";
    const float I = T.Inner, Ph = 3.0f, Dz0 = 14.05f, Dz1 = 15.15f, Dh = 2.3f;   // the ceiling, the doorway in the west wall

    /// <param name="besideBlock">a heavy door's block stands against the room's south wall: nothing is hung there</param>
    public static void Build(AnnexKit kit, Node3D hall, int zone, Material wall, bool besideBlock)
    {
        float x0 = T.PowerRoomMin.X, z0 = T.PowerRoomMin.Z, cx = (x0 + I) / 2, cz = (z0 + I) / 2;
        void B(float x, float y, float z, float sx, float sy, float sz, Material m, float tile = 1f) => kit.Box(new Vector3(x, y, z), new Vector3(sx, sy, sz), m, tile, collide: false);

        var steel = AnnexMesh.Solid(new Color(0.36f, 0.37f, 0.39f), 0.45f, 0.6f);
        var dark = AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.8f);
        var paint = AnnexMesh.Solid(new Color(0.40f, 0.45f, 0.41f), 0.7f);
        var yellow = AnnexMesh.Solid(new Color(0.78f, 0.62f, 0.1f), 0.6f);
        var copper = AnnexMesh.Solid(new Color(0.46f, 0.28f, 0.17f), 0.4f, 0.6f);
        var ceramic = AnnexMesh.Solid(new Color(0.27f, 0.16f, 0.12f), 0.6f);
        var pale = AnnexMesh.Solid(new Color(0.78f, 0.77f, 0.7f), 0.7f);
        var red = AnnexMesh.Solid(new Color(0.55f, 0.1f, 0.08f), 0.6f);
        var blue = AnnexMesh.Solid(new Color(0.12f, 0.2f, 0.45f), 0.6f);
        var trim = AnnexMesh.Solid(zone switch { 1 => new Color(0.55f, 0.28f, 0.1f), 2 => new Color(0.15f, 0.3f, 0.5f), _ => new Color(0.65f, 0.52f, 0.12f) }, 0.6f, 0.3f);
        var dado = AnnexKit.Mat("metalpanels.jpg", zone == 1 ? new Color(0.62f, 0.62f, 0.6f) : new Color(0.82f, 0.82f, 0.8f));
        var lining = AnnexKit.Mat("concretewall.jpg", new Color(0.86f, 0.87f, 0.84f));
        var tread = AnnexKit.Mat("metal3.jpg", new Color(0.8f, 0.8f, 0.8f));

        var on = new Node3D { Name = OnName, Visible = false }; var off = new Node3D { Name = OffName };
        hall.AddChild(on); hall.AddChild(off);
        var greenLit = AnnexMesh.Solid(new Color(0.25f, 0.95f, 0.35f), 0.4f, 0f, 1.6f); var greenOut = AnnexMesh.Solid(new Color(0.06f, 0.2f, 0.09f), 0.6f);
        var redLit = AnnexMesh.Solid(new Color(1f, 0.16f, 0.1f), 0.4f, 0f, 1.6f); var redOut = AnnexMesh.Solid(new Color(0.26f, 0.05f, 0.04f), 0.6f);
        // a lamp facing west (-x) or, turned, north (+z)
        void Lamp(Vector3 at, bool green, float r = 0.022f, bool north = false)
        {
            var rot = north ? new Vector3(90, 0, 0) : new Vector3(0, 0, 90);
            AnnexMesh.Cyl(on, at, r, 0.03f, green ? greenLit : redOut, rot, 12);
            AnnexMesh.Cyl(off, at, r, 0.03f, green ? greenOut : redLit, rot, 12);
        }

        // ---------------------------------------------------------------- the shell
        // solid 0.2 m walls in the hall's own wall texture, running straight on from it; the hall's walls are the other two sides
        void W(Vector3 c, Vector3 s) => kit.Box(c, s, wall, aligned: true);
        W(new Vector3(x0 - 0.1f, Ph / 2, (z0 - 0.2f + Dz0) / 2), new Vector3(0.2f, Ph, Dz0 - z0 + 0.2f));
        W(new Vector3(x0 - 0.1f, Ph / 2, (Dz1 + I) / 2), new Vector3(0.2f, Ph, I - Dz1));
        W(new Vector3(x0 - 0.1f, (Dh + Ph) / 2, (Dz0 + Dz1) / 2), new Vector3(0.2f, Ph - Dh, Dz1 - Dz0));
        W(new Vector3(cx, Ph / 2, z0 - 0.1f), new Vector3(I - x0, Ph, 0.2f));
        kit.Box(new Vector3(cx - 0.1f, Ph + 0.05f, cz - 0.1f), new Vector3(I - x0 + 0.2f, 0.1f, I - z0 + 0.2f), lining);
        // the concrete lining inside (1.5 cm), all round
        const float lt = 0.015f;
        void L(Vector3 c, Vector3 s) => kit.Box(c, s, lining, collide: false, aligned: true);
        L(new Vector3(x0 + lt / 2, Ph / 2, (z0 + Dz0) / 2), new Vector3(lt, Ph - 0.004f, Dz0 - z0));
        L(new Vector3(x0 + lt / 2, Ph / 2, (Dz1 + I) / 2), new Vector3(lt, Ph - 0.004f, I - Dz1));
        L(new Vector3(x0 + lt / 2, (Dh + Ph) / 2, (Dz0 + Dz1) / 2), new Vector3(lt, Ph - Dh - 0.004f, Dz1 - Dz0));
        L(new Vector3(cx, Ph / 2, z0 + lt / 2), new Vector3(I - x0 - 2 * lt, Ph - 0.004f, lt));
        // (on the hall's two walls it stands 4.5 cm out: a chamber behind one has its own front face 3 cm inside the hall)
        L(new Vector3(cx, Ph / 2, I - 0.045f + lt / 2), new Vector3(I - x0 - 2 * lt, Ph - 0.004f, lt));
        L(new Vector3(I - 0.045f + lt / 2, Ph / 2, cz), new Vector3(lt, Ph - 0.004f, I - z0 - 0.02f));
        // the door frame, 1 cm into the opening and 4 cm proud of both faces; a tread plate over the sill
        foreach (var (z, s) in new[] { (Dz0, -1f), (Dz1, 1f) })
        {
            B(x0 - 0.1f, 1.145f, z + s * 0.045f, 0.28f, 2.29f, 0.11f, steel);
            foreach (float y in new[] { 0.35f, 1.15f, 1.95f }) B(x0 - 0.244f, y, z + s * 0.05f, 0.012f, 0.03f, 0.03f, dark);   // its bolts
        }
        B(x0 - 0.1f, 2.345f, (Dz0 + Dz1) / 2, 0.28f, 0.11f, Dz1 - Dz0 + 0.2f, steel);
        B(x0 - 0.1f, 0.01f, (Dz0 + Dz1) / 2, 0.27f, 0.018f, Dz1 - Dz0 - 0.024f, yellow);
        // outside: a corner post, a roof kerb, the hall's dado and trim
        float wx = x0 - 0.2f, sz = z0 - 0.2f;   // the outer faces
        B(wx - 0.025f, 1.47f, sz - 0.025f, 0.1f, 2.94f, 0.1f, steel);
        B(wx - 0.01f, 3.04f, cz - 0.12f, 0.12f, 0.2f, I - z0 + 0.22f, steel);
        if (!besideBlock) B(cx + 0.02f, 3.04f, sz - 0.01f, I - x0 + 0.13f, 0.2f, 0.12f, steel);
        void Dado(float a, float b, bool west)
        {
            float m = (a + b) / 2, l = b - a;
            if (west) { kit.Box(new Vector3(wx - 0.035f, 0.63f, m), new Vector3(0.05f, 1.26f, l), dado, 1.5f, false); B(wx - 0.04f, 1.3f, m, 0.075f, 0.08f, l, trim); }
            else { kit.Box(new Vector3(m, 0.63f, sz - 0.035f), new Vector3(l, 1.26f, 0.05f), dado, 1.5f, false); B(m, 1.3f, sz - 0.04f, l, 0.08f, 0.075f, trim); }
        }
        Dado(sz + 0.03f, Dz0 - 0.105f, true); Dado(Dz1 + 0.105f, I - 0.07f, true);
        if (!besideBlock)
        {
            Dado(wx + 0.03f, I - 0.095f, false);
            // the louvre in the south wall
            B(14.3f, 2.1f, sz - 0.02f, 1.02f, 0.82f, 0.05f, steel);
            AnnexPanel.Box(kit.Root, new Vector3(14.3f, 2.1f, sz - 0.05f), new Vector3(0.9f, 0.7f, 0.03f), new AnnexPanel.Face(dark), front: new AnnexPanel.Face(AnnexPanel.Cb("vent.jpg"), 1f, new Rect2(0, 0, 1, 1)));
            kit.Plate("SWITCHROOM\nKEEP CLEAR", new Vector3(13.1f, 1.95f, sz - 0.008f), 180, 0.7f, AnnexPlates.Style.Caution);
        }
        kit.Plate("TRAM POWER", new Vector3(wx - 0.008f, 2.62f, 14.6f), -90, 1.0f, AnnexPlates.Style.Hazard);
        kit.Plate("DANGER\nHIGH VOLTAGE", new Vector3(wx - 0.008f, 1.85f, 13.1f), -90, 0.75f, AnnexPlates.Style.Danger);
        // a lamp by the doorway, to be seen from the hall: red while the station is dark, green with its power on
        B(wx - 0.02f, 2.62f, 13.75f, 0.04f, 0.3f, 0.16f, dark);
        Lamp(new Vector3(wx - 0.05f, 2.69f, 13.75f), true, 0.045f); Lamp(new Vector3(wx - 0.05f, 2.55f, 13.75f), false, 0.045f);
        // conduits from the roof up to the hall's ceiling, clipped to the east wall
        foreach (float z in new[] { 12.9f, 13.1f, 13.3f }) Rod(new Vector3(I - 0.12f, 5.02f, z), 0.045f, 3.84f, steel, 'y');
        foreach (float y in new[] { 3.6f, 4.9f, 6.2f }) B(I - 0.1f, y, 13.1f, 0.18f, 0.05f, 0.62f, dark);

        void Rod(Vector3 at, float r, float len, Material m, char axis, int seg = 12) => AnnexMesh.Cyl(kit.Root, at, r, len, m, axis switch { 'x' => new Vector3(0, 0, 90), 'z' => new Vector3(90, 0, 0), _ => Vector3.Zero }, seg);

        // ---------------------------------------------------------------- the floor: tread plate, a rubber mat before the switchgear
        B(cx, 0.007f, cz, I - x0 - 0.05f, 0.012f, I - z0 - 0.05f, tread);
        B(14.62f, 0.017f, 13.6f, 1.0f, 0.014f, 1.9f, dark);
        foreach (float x in new[] { 14.15f, 15.09f }) B(x, 0.024f, 13.6f, 0.05f, 0.016f, 1.88f, yellow);

        // ---------------------------------------------------------------- the switchgear cubicle (east wall, south end)
        var blank = new AnnexPanel.Face(AnnexPanel.Cb("controlpanel.jpg", new Color(1.25f, 1.3f, 1.25f)), 1f, new Rect2(0.52f, 0.06f, 0.44f, 0.66f));
        const float ca = 12.47f, cb = 13.55f, cf = 15.30f;   // its two ends, its front
        float cm = (ca + cb) / 2;
        B((cf + 15.87f) / 2 + 0.02f, 0.06f, cm, 0.53f, 0.1f, cb - ca - 0.04f, dark);
        AnnexPanel.Box(kit.Root, new Vector3((cf + 15.87f) / 2, 1.11f, cm), new Vector3(15.87f - cf, 2.0f, cb - ca), blank,
            left: new AnnexPanel.Face(AnnexPanel.Cb("controlpanel2.jpg", new Color(1.25f, 1.3f, 1.25f)), 1f, new Rect2(0.505f, 0.035f, 0.49f, 0.835f)));
        B((cf + 15.87f) / 2 - 0.01f, 2.14f, cm, 15.87f - cf + 0.02f, 0.06f, cb - ca + 0.02f, steel);
        foreach (float z in new[] { ca + 0.015f, cb - 0.015f }) B(cf - 0.008f, 1.11f, z, 0.024f, 1.99f, 0.04f, steel);
        B(cf - 0.03f, 0.98f, cb - 0.1f, 0.03f, 0.2f, 0.025f, steel); B(cf - 0.01f, 0.98f, cb - 0.1f, 0.022f, 0.26f, 0.05f, dark);   // the door handle
        kit.Collider(new Vector3((cf + I) / 2, 1.08f, cm), new Vector3(I - cf, 2.16f, cb - ca));

        // ---------------------------------------------------------------- the main breaker (the lever's panel, z 14.1)
        float lz = T.PowerLeverAt.Z, ly = T.PowerLeverAt.Y;
        B(15.847f, 1.11f, lz, 0.06f, 1.98f, 0.96f, paint);                     // face at 15.817
        foreach (float s in new[] { -1f, 1f }) B(15.80f, 1.11f, lz + s * 0.47f, 0.14f, 2.0f, 0.05f, steel);
        foreach (float y in new[] { 0.135f, 2.085f }) B(15.80f, y, lz, 0.14f, 0.05f, 0.89f, steel);
        // the lever's plate, yellow in a black frame
        B(15.812f, ly, lz, 0.03f, 0.66f, 0.46f, dark); B(15.806f, ly, lz, 0.03f, 0.6f, 0.4f, yellow);
        kit.Plate("MAIN BREAKER", new Vector3(15.786f, ly + 0.24f, lz), -90, 0.34f, AnnexPlates.Style.Black);
        kit.Plate("ON", new Vector3(15.786f, ly - 0.19f, lz - 0.13f), -90, 0.11f, AnnexPlates.Style.White);
        kit.Plate("OFF", new Vector3(15.786f, ly + 0.12f, lz - 0.13f), -90, 0.11f, AnnexPlates.Style.White);
        // three gauges: volts, amps, hertz; their needles lie at the stop while the power is off
        for (int k = 0; k < 3; k++)
        {
            float z = lz + (k - 1) * 0.28f, y = 1.9f;
            B(15.80f, y, z, 0.06f, 0.23f, 0.23f, dark); B(15.768f, y + 0.01f, z, 0.012f, 0.17f, 0.19f, pale);
            for (int t = 0; t < 7; t++)
            {
                float a = Mathf.DegToRad(-60 + 20 * t);
                kit.Box(new Vector3(15.7595f, y - 0.045f + 0.105f * Mathf.Cos(a), z + 0.105f * Mathf.Sin(a) * 0.8f), new Vector3(0.004f, 0.014f, 0.005f), t == 6 ? red : dark, 1f, false);
            }
            foreach (var (h, deg) in new[] { (on, new[] { 14f, -8f, 2f }[k]), (off, -62f) })
            {
                float a = Mathf.DegToRad(deg);
                AnnexMesh.Box(h, new Vector3(15.753f, y - 0.045f + 0.042f * Mathf.Cos(a), z + 0.042f * Mathf.Sin(a)), new Vector3(0.004f, 0.09f, 0.005f), dark, new Vector3(deg, 0, 0));
            }
            B(15.753f, y - 0.05f, z, 0.012f, 0.026f, 0.026f, dark);
        }
        for (int k = 0; k < 4; k++) { B(15.808f, 1.7f, lz - 0.3f + k * 0.2f, 0.03f, 0.06f, 0.06f, steel); Lamp(new Vector3(15.785f, 1.7f, lz - 0.3f + k * 0.2f), k > 0); }
        // the fuses: three cartridges between copper clips
        B(15.812f, 0.55f, lz, 0.03f, 0.56f, 0.74f, dark);
        for (int k = 0; k < 3; k++)
        {
            float z = lz + (k - 1) * 0.23f;
            Rod(new Vector3(15.745f, 0.55f, z), 0.038f, 0.26f, pale, 'y'); foreach (float s in new[] { -1f, 1f }) { Rod(new Vector3(15.745f, 0.55f + s * 0.155f, z), 0.042f, 0.05f, copper, 'y'); B(15.78f, 0.55f + s * 0.155f, z, 0.05f, 0.036f, 0.05f, copper); }
            B(15.79f, 0.55f + 0.225f, z, 0.024f, 0.08f, 0.03f, copper);
        }

        // ---------------------------------------------------------------- the transformer (north-east corner), oil-cooled, behind a rail
        const float tx0 = 14.68f, tx1 = 15.74f, tz0 = 15.02f, tz1 = 15.72f;
        float tx = (tx0 + tx1) / 2, tz = (tz0 + tz1) / 2;
        var tank = AnnexKit.Mat("dirtymetal.jpg", new Color(0.82f, 0.95f, 0.85f));
        B(tx - 0.03f, 0.045f, tz - 0.03f, 1.32f, 0.06f, 0.96f, dark);                              // the drip tray
        foreach (float z in new[] { tz0 + 0.1f, tz1 - 0.1f }) B(tx, 0.115f, z, 1.0f, 0.09f, 0.1f, steel);
        B(tx, 0.7f, tz, tx1 - tx0, 1.08f, tz1 - tz0, tank); B(tx, 1.27f, tz, tx1 - tx0 + 0.07f, 0.06f, tz1 - tz0 + 0.07f, paint);
        for (float x = tx0 + 0.09f; x < tx1 - 0.05f; x += 0.088f) B(x, 0.68f, tz0 - 0.065f, 0.024f, 0.8f, 0.14f, tank);   // the cooling fins
        for (float z = tz0 + 0.09f; z < tz1 - 0.05f; z += 0.088f) B(tx0 - 0.065f, 0.68f, z, 0.14f, 0.8f, 0.024f, tank);
        foreach (float y in new[] { 0.33f, 1.03f }) { Rod(new Vector3(tx, y, tz0 - 0.09f), 0.03f, tx1 - tx0 - 0.06f, paint, 'x'); Rod(new Vector3(tx0 - 0.09f, y, tz), 0.03f, tz1 - tz0 - 0.06f, paint, 'z'); }
        for (int k = 0; k < 6; k++) foreach (float z in new[] { tz0 + 0.0f, tz1 - 0.0f }) Rod(new Vector3(tx0 + 0.08f + k * 0.18f, 1.306f, z), 0.015f, 0.016f, dark, 'y', 6);   // the lid's bolts
        Rod(new Vector3(tx, 1.52f, tz1 - 0.08f), 0.1f, 0.8f, tank, 'x', 18);                       // the oil conservator, its feet and end caps
        foreach (float s in new[] { -1f, 1f }) { Rod(new Vector3(tx + s * 0.41f, 1.52f, tz1 - 0.08f), 0.115f, 0.03f, paint, 'x', 18); B(tx + s * 0.25f, 1.36f, tz1 - 0.08f, 0.05f, 0.13f, 0.1f, steel); }
        for (int k = 0; k < 3; k++)
        {
            // a bushing: brown porcelain sheds on a stem, a copper cap, the lead up into the trunking
            float x = tx + (k - 1) * 0.33f, z = tz0 + 0.24f;
            Rod(new Vector3(x, 1.52f, z), 0.034f, 0.44f, ceramic, 'y');
            Rod(new Vector3(x, 1.315f, z), 0.075f, 0.03f, steel, 'y');
            for (int d = 0; d < 5; d++) AnnexMesh.Cyl(kit.Root, new Vector3(x, 1.38f + d * 0.075f, z), 0.078f, 0.035f, ceramic, null, 14, 0.045f);
            Rod(new Vector3(x, 1.765f, z), 0.03f, 0.06f, copper, 'y');
            Rod(new Vector3(x, 2.13f, z), 0.016f, 0.68f, AnnexMesh.Solid(k switch { 0 => new Color(0.5f, 0.1f, 0.08f), 1 => new Color(0.6f, 0.5f, 0.1f), _ => new Color(0.12f, 0.2f, 0.45f) }, 0.7f), 'y', 8);
        }
        // the guard rail, with a plate on each side
        const float gx = 14.38f, gz = 14.74f;
        foreach (var (x, z) in new[] { (gx, gz), (gx, 15.82f), (15.1f, gz), (15.66f, gz) }) B(x, 0.53f, z, 0.045f, 1.05f, 0.045f, yellow);
        foreach (float y in new[] { 0.58f, 1.03f })
        {
            Rod(new Vector3((gx + 15.66f) / 2, y, gz), 0.017f, 15.66f - gx, yellow, 'x', 8);
            Rod(new Vector3(gx, y, (gz + 15.86f) / 2), 0.017f, 15.86f - gz, yellow, 'z', 8);
        }
        kit.Plate("DANGER - HIGH VOLTAGE", new Vector3(gx - 0.036f, 0.8f, 15.28f), -90, 0.72f, AnnexPlates.Style.Danger);
        kit.Plate("DANGER - HIGH VOLTAGE", new Vector3(14.76f, 0.8f, gz - 0.036f), 180, 0.6f, AnnexPlates.Style.Danger);
        kit.Collider(new Vector3((gx - 0.03f + I) / 2, 1.0f, (gz - 0.03f + I) / 2), new Vector3(I - gx + 0.03f, 2.0f, I - gz + 0.03f));

        // ---------------------------------------------------------------- busbar trunking: transformer, breaker, cubicle
        B(tx - 0.02f, 2.56f, tz0 + 0.24f, 1.0f, 0.2f, 0.26f, paint);
        B(15.66f, 2.58f, 13.78f, 0.26f, 0.2f, 2.5f, paint);
        foreach (float z in new[] { 12.75f, 13.6f, 14.45f }) { B(15.66f, 2.58f, z, 0.28f, 0.22f, 0.05f, steel); foreach (float s in new[] { -1f, 1f }) Rod(new Vector3(15.66f + s * 0.11f, 2.845f, z), 0.01f, 0.305f, steel, 'y', 6); }
        foreach (float x in new[] { 14.8f, 15.35f }) { B(x, 2.56f, tz0 + 0.24f, 0.05f, 0.22f, 0.28f, steel); foreach (float s in new[] { -1f, 1f }) Rod(new Vector3(x, 2.835f, tz0 + 0.24f + s * 0.11f), 0.01f, 0.325f, steel, 'y', 6); }
        B(15.66f, 2.325f, cm, 0.2f, 0.31f, 0.4f, paint);                                          // the drops
        foreach (float s in new[] { -1f, 0f, 1f }) Rod(new Vector3(15.8f, 2.295f, lz + s * 0.22f), 0.03f, 0.37f, steel, 'y');

        // ---------------------------------------------------------------- south wall: the station battery, the distribution board over it
        const float rx0 = 12.62f, rx1 = 14.18f, rz0 = 12.44f, rz1 = 12.82f;
        float rx = (rx0 + rx1) / 2, rz = (rz0 + rz1) / 2;
        foreach (float x in new[] { rx0, rx1 }) foreach (float z in new[] { rz0, rz1 }) B(x, 0.57f, z, 0.04f, 1.1f, 0.04f, steel);
        foreach (float y in new[] { 0.16f, 0.66f, 1.1f }) { B(rx, y, rz, rx1 - rx0 - 0.045f, 0.03f, rz1 - rz0 + 0.03f, steel); B(rx, y - 0.005f, rz1 + 0.03f, rx1 - rx0 + 0.05f, 0.06f, 0.02f, steel); }
        for (int row = 0; row < 2; row++)
            for (int k = 0; k < 6; k++)
            {
                float x = rx0 + 0.155f + k * 0.25f, y = 0.175f + row * 0.5f;
                B(x, y + 0.125f, rz + 0.01f, 0.2f, 0.25f, 0.29f, dark); B(x, y + 0.262f, rz + 0.01f, 0.206f, 0.024f, 0.296f, k % 2 == 0 ? red : blue);
                B(x, y + 0.13f, rz + 0.158f, 0.12f, 0.09f, 0.006f, pale);                          // its label
                foreach (float s in new[] { -1f, 1f }) Rod(new Vector3(x + s * 0.06f, y + 0.294f, rz + 0.06f), 0.014f, 0.04f, copper, 'y', 8);
                if (k < 5) B(x + 0.125f, y + 0.317f, rz + 0.06f, 0.15f, 0.01f, 0.03f, copper);      // the link to the next cell
            }
        kit.Collider(new Vector3(rx, 0.57f, 12.62f), new Vector3(rx1 - rx0 + 0.05f, 1.14f, 0.47f));
        // the board: an open steel box, two rows of breakers, a lamp to each row
        const float bw = 1.2f, by = 1.82f;
        B(rx, by, 12.475f, bw, 0.9f, 0.11f, paint);                                                // face at 12.53
        foreach (float s in new[] { -1f, 1f }) { B(rx + s * (bw / 2 - 0.02f), by, 12.545f, 0.05f, 0.92f, 0.06f, steel); B(rx, by + s * 0.435f, 12.545f, bw - 0.09f, 0.05f, 0.06f, steel); }
        for (int row = 0; row < 2; row++)
        {
            float y = by + 0.13f - row * 0.34f;
            B(rx, y, 12.535f, 1.0f, 0.2f, 0.02f, dark); B(rx, y - 0.135f, 12.533f, 1.0f, 0.045f, 0.012f, pale);
            for (int k = 0; k < 9; k++)
            {
                float x = rx - 0.44f + k * 0.1f;
                B(x, y, 12.56f, 0.075f, 0.15f, 0.04f, steel);
                bool tripped = (k * 5 + row * 3) % 11 == 7;
                B(x, y + (tripped ? -0.025f : 0.025f), 12.592f, 0.03f, 0.05f, 0.03f, tripped ? red : dark);
            }
            Lamp(new Vector3(rx + 0.49f, y, 12.555f), row == 0, 0.018f, true);
        }
        kit.Plate("STATION SUPPLY", new Vector3(rx, by + 0.325f, 12.54f), 0, 0.62f, AnnexPlates.Style.Black);
        foreach (float dx in new[] { -0.36f, -0.24f, 0.3f }) Rod(new Vector3(rx + dx, 2.635f, 12.48f), 0.028f, 0.72f, steel, 'y');
        B(rx, 2.8f, 12.48f, bw, 0.04f, 0.1f, dark);
        // the cable ladder in the corner, its cables going down through the floor
        foreach (float x in new[] { 14.5f, 14.95f }) B(x, 1.5f, 12.46f, 0.035f, 2.97f, 0.07f, steel);
        for (float y = 0.25f; y < 2.9f; y += 0.35f) B(14.725f, y, 12.45f, 0.41f, 0.03f, 0.03f, steel);
        for (int k = 0; k < 5; k++) Rod(new Vector3(14.58f + k * 0.073f, 1.5f, 12.496f), 0.028f, 2.95f, k == 3 ? red : dark, 'y', 8);
        foreach (float y in new[] { 0.6f, 1.65f, 2.7f }) B(14.725f, y, 12.531f, 0.38f, 0.035f, 0.012f, steel);

        // the battery lamp over the doorway: lit only while the station is dark, so the breaker can be found
        // (not named Omni*: TramNetwork dims and reddens those)
        B(x0 + 0.04f, 2.66f, 14.6f, 0.05f, 0.16f, 0.42f, steel);
        foreach (float s in new[] { -0.1f, 0.1f })
        {
            AnnexMesh.Box(on, new Vector3(x0 + 0.078f, 2.66f, 14.6f + s), new Vector3(0.03f, 0.09f, 0.15f), pale);
            AnnexMesh.Box(off, new Vector3(x0 + 0.078f, 2.66f, 14.6f + s), new Vector3(0.03f, 0.09f, 0.15f), AnnexMesh.Solid(new Color(1f, 0.86f, 0.62f), 0.4f, 0f, 1.3f));
        }
        off.AddChild(new OmniLight3D { Name = "Emergency", Position = new Vector3(x0 + 1.2f, 2.4f, 14.3f), LightColor = new Color(1f, 0.84f, 0.62f), LightEnergy = 0.7f, OmniRange = 3.4f, OmniAttenuation = 1.2f });

        // ---------------------------------------------------------------- by the doorway: the lock-out board, CB's fuse box, the earthing bar
        B(x0 + 0.028f, 1.5f, 13.45f, 0.026f, 0.62f, 0.66f, yellow);
        kit.Plate("LOCK OUT - TAG OUT", new Vector3(x0 + 0.053f, 1.71f, 13.45f), 90, 0.56f, AnnexPlates.Style.Danger);
        for (int k = 0; k < 4; k++)
        {
            float z = 13.24f + k * 0.14f;
            B(x0 + 0.055f, 1.55f, z, 0.03f, 0.014f, 0.014f, steel);
            if (k == 2) continue;   // one lock is out
            foreach (float s in new[] { -1f, 1f }) B(x0 + 0.056f, 1.505f, z + s * 0.018f, 0.008f, 0.07f, 0.008f, steel);
            B(x0 + 0.056f, 1.44f, z, 0.024f, 0.07f, 0.06f, k == 1 ? blue : red);
            B(x0 + 0.05f, 1.32f, z, 0.004f, 0.12f, 0.06f, pale);                                   // its tag
        }
        // (its door from CB's own fuse box art, which lies upside down in the atlas; the CB prop itself is hand-sized)
        var boxSide = new AnnexPanel.Face(AnnexPanel.Cb("ElecBox.jpg", new Color(1.3f, 1.3f, 1.3f)), 1f, new Rect2(0.3f, 0.04f, 0.16f, 0.36f));
        AnnexPanel.Box(kit.Root, new Vector3(13.3f, 1.62f, I - 0.095f), new Vector3(0.56f, 0.76f, 0.15f), boxSide,
            front: new AnnexPanel.Face(AnnexPanel.Cb("ElecBox.jpg", new Color(1.5f, 1.5f, 1.5f)), 1f, new Rect2(0.515f, 0.655f, 0.465f, -0.64f)));
        B(13.3f, 2.015f, I - 0.1f, 0.6f, 0.03f, 0.18f, steel); B(13.07f, 1.6f, I - 0.178f, 0.03f, 0.12f, 0.02f, dark);
        foreach (float y in new[] { 1.38f, 1.86f }) Rod(new Vector3(13.59f, y, I - 0.165f), 0.012f, 0.09f, steel, 'y', 8);
        foreach (float x in new[] { 13.22f, 13.38f }) Rod(new Vector3(x, 2.5f, I - 0.08f), 0.022f, 0.96f, steel, 'y', 8);
        B(13.4f, 0.32f, I - 0.076f, 1.6f, 0.05f, 0.012f, copper);
        foreach (float x in new[] { 12.75f, 13.4f, 14.05f }) B(x, 0.32f, I - 0.06f, 0.05f, 0.09f, 0.03f, ceramic);
    }
}
