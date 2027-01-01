using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;

namespace ScpcbD.Annex;

/// <summary>
/// Facility equipment and furniture for the annex rooms: desks, control consoles, steel lockers,
/// a vending machine, a bed, bookcases, a chess table, ceiling light fixtures, wall vents and pipe
/// runs. All face -z, floor at y = 0, sizes in metres.
/// </summary>
public static class AnnexEquip
{
    internal static MeshInstance3D RB(Node3D r, Vector3 c, Vector3 s, float rad, Material m, Vector3? rot = null, float uv = 1f) =>
        Inst(AnnexMeshX.RoundBox(s, rad, 3, uv), m, r, c, rot);

    static readonly Dictionary<Color, StandardMaterial3D> SteelCache = new();
    /// <summary>Painted steel: matte, worn, scuffed (like CB's cabinets and electrical boxes).</summary>
    static Material Steel(Color? tint = null)
    {
        var c = tint ?? new Color(0.72f, 0.74f, 0.77f);
        if (SteelCache.TryGetValue(c, out var m)) return m;
        m = new StandardMaterial3D { CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        MatteShading(m);
        Detail(m, c.Lightened(0.12f), true);
        SteelCache[c] = m;
        return m;
    }
    static Material Dark => Solid(new Color(0.09f, 0.09f, 0.1f), 0.5f, 0.3f);
    static Material Wood => ScpcbD.Annex.AnnexKit.Mat("wood.jpg");

    public static Node3D Make(string name)
    {
        var r = new Node3D { Name = name };
        switch (name)
        {
            case "desk": Desk(r); break;
            case "console": Console(r); break;
            case "locker": Locker(r); break;
            case "vending": Vending(r); break;
            case "bed": Bed(r); break;
            case "bookcase": Bookcase(r); break;
            case "chesstable": ChessTable(r); break;
            case "fixture": Fixture(r, false); break;
            case "fixturecage": Fixture(r, true); break;
            case "vent": Vent(r); break;
            case "breakerbox": BreakerBox(r); break;
            case "breakerbox_plain": BreakerBox(r, false); break;
        }
        return r;
    }

    /// <summary>An office desk: wooden top, a drawer pedestal, steel legs, a modesty panel.</summary>
    static void Desk(Node3D r)
    {
        RB(r, new Vector3(0, 0.76f, 0), new Vector3(1.6f, 0.04f, 0.8f), 0.015f, Wood, null, 1.5f);
        RB(r, new Vector3(0.52f, 0.37f, 0.02f), new Vector3(0.48f, 0.72f, 0.7f), 0.01f, Steel(new Color(0.55f, 0.57f, 0.6f)));
        for (int i = 0; i < 3; i++)
        {
            RB(r, new Vector3(0.52f, 0.6f - i * 0.22f, -0.335f), new Vector3(0.44f, 0.19f, 0.02f), 0.006f, Steel(new Color(0.62f, 0.64f, 0.67f)));
            Box(r, new Vector3(0.52f, 0.62f - i * 0.22f, -0.35f), new Vector3(0.14f, 0.02f, 0.02f), Dark);
        }
        foreach (float x in new[] { -0.76f }) foreach (float z in new[] { -0.36f, 0.36f })
                Box(r, new Vector3(x, 0.37f, z), new Vector3(0.04f, 0.74f, 0.04f), Steel(new Color(0.4f, 0.42f, 0.45f)));
        Box(r, new Vector3(-0.24f, 0.45f, 0.34f), new Vector3(1.02f, 0.5f, 0.015f), Steel(new Color(0.55f, 0.57f, 0.6f))); // modesty panel stops at the pedestal
    }

    /// <summary>
    /// A control console dressed in CB's control-panel art: two cabinet fronts, a sloped switch
    /// panel, a row of lamps, CB's own monitor on a riser and CB's keyboard on a pull-out tray.
    /// </summary>
    static void Console(Node3D r)
    {
        var sides = new AnnexPanel.Face(AnnexPanel.Cb("metalpanels.jpg", new Color(0.72f, 0.74f, 0.72f)), 1f);
        var cp1 = AnnexPanel.Cb("controlpanel.jpg");
        var cp2 = AnnexPanel.Cb("controlpanel2.jpg");
        // body: two 0.9 m cabinets (front z = -0.30)
        AnnexPanel.Box(r, new Vector3(-0.45f, 0.45f, 0.05f), new Vector3(0.9f, 0.9f, 0.7f), sides, front: new AnnexPanel.Face(cp2, Region: new Rect2(0.505f, 0.505f, 0.49f, 0.49f)));
        AnnexPanel.Box(r, new Vector3(0.45f, 0.45f, 0.05f), new Vector3(0.9f, 0.9f, 0.7f), sides, front: new AnnexPanel.Face(cp1, Region: new Rect2(0.505f, 0.505f, 0.49f, 0.49f)));
        // sloped switch panel (its art reads from the operator's side)
        AnnexPanel.Box(r, new Vector3(0, 0.98f, -0.05f), new Vector3(1.78f, 0.06f, 0.62f), sides,
            top: new AnnexPanel.Face(cp2, Region: new Rect2(0.505f, 0.32f, 0.49f, -0.3f)), rotDeg: new Vector3(-18, 0, 0));
        // status lamps along the panel's back edge
        var lamps = new[] { new Color(1f, 0.2f, 0.1f), new Color(0.2f, 1f, 0.3f), new Color(1f, 0.8f, 0.2f) };
        for (int i = 0; i < 8; i++)
            Ball(r, new Vector3(-0.7f + i * 0.2f, 1.1f, 0.2f), 0.016f, Solid(lamps[(i * 7) % 3], 0.3f, 0, 2.5f));
        // CB's monitor on a riser at the back
        AnnexPanel.Box(r, new Vector3(0.55f, 1.0f, 0.3f), new Vector3(0.5f, 0.2f, 0.2f), sides);
        CbProp(r, @"GFX\map\Props\monitor.x", new Vector3(0.55f, 1.1f, 0.3f), 180);
        // pull-out keyboard tray with CB's keyboard
        RB(r, new Vector3(-0.3f, 0.78f, -0.4f), new Vector3(0.6f, 0.03f, 0.22f), 0.01f, Dark);
        CbProp(r, @"GFX\map\Props\keyboard.x", new Vector3(-0.3f, 0.795f, -0.42f), 180);
        // kick plate
        Box(r, new Vector3(0, 0.06f, -0.31f), new Vector3(1.78f, 0.12f, 0.02f), Dark);
    }

    /// <summary>A CB prop model inside an annex model (CB room-scale units, as FillRoom sizes them).</summary>
    public static Node3D? CbProp(Node3D parent, string cbPath, Vector3 pos, float yawDeg = 0, float scale = 1f)
    {
        var m = ScpcbD.World.ModelBuilder.Instantiate(ScpcbD.Core.GamePaths.Resolve(cbPath));
        if (m == null) { GD.PushWarning($"annex: CB prop missing: {cbPath}"); return null; }
        m.Scale = Vector3.One * scale * AnnexKit.CbPropScale(cbPath) * ScpcbD.Formats.RMesh.RoomScale * ScpcbD.Core.Units.BlitzToMeters;
        var holder = new Node3D { Position = pos, RotationDegrees = new Vector3(0, yawDeg, 0) };
        holder.AddChild(m);
        parent.AddChild(holder);
        return holder;
    }

    /// <summary>A tall steel locker cabinet with two doors, handles and louvres.</summary>
    static void Locker(Node3D r)
    {
        var steel = Steel(new Color(0.6f, 0.63f, 0.68f));
        RB(r, new Vector3(0, 1.0f, 0), new Vector3(0.9f, 2.0f, 0.55f), 0.015f, steel);
        Box(r, new Vector3(0, 1.0f, -0.279f), new Vector3(0.006f, 1.9f, 0.01f), Dark);
        foreach (float x in new[] { -0.06f, 0.06f }) Box(r, new Vector3(x, 1.05f, -0.29f), new Vector3(0.025f, 0.18f, 0.03f), Solid(new Color(0.75f, 0.76f, 0.78f), 0.3f, 0.9f));
        foreach (float x in new[] { -0.23f, 0.23f })
            for (int i = 0; i < 5; i++) Box(r, new Vector3(x, 1.75f - i * 0.04f, -0.279f), new Vector3(0.26f, 0.012f, 0.01f), Dark);
        Box(r, new Vector3(0, 0.03f, 0), new Vector3(0.92f, 0.06f, 0.57f), Dark);
    }

    /// <summary>A vending machine: lit glass front with rows of snacks, a coin panel, a pick-up flap.</summary>
    static void Vending(Node3D r)
    {
        // cabinet front at z = -0.40; the display window stands proud of it in a frame:
        // lit back panel -0.42, snacks and shelves -0.42..-0.48, glass -0.49, frame to -0.50
        var red = Solid(new Color(0.5f, 0.08f, 0.08f), 0.4f, 0.4f);
        RB(r, new Vector3(0, 0.95f, 0), new Vector3(1.0f, 1.9f, 0.8f), 0.03f, red);
        Box(r, new Vector3(-0.12f, 1.12f, -0.41f), new Vector3(0.66f, 1.2f, 0.02f), Solid(new Color(0.85f, 0.88f, 0.9f), 0.3f, 0, 0.35f));
        var rnd = new System.Random(11);
        var shelf = Solid(new Color(0.6f, 0.6f, 0.6f), 0.3f, 0.8f);
        for (int row = 0; row < 5; row++)
        {
            for (int i = 0; i < 5; i++)
                if (rnd.Next(4) != 0)
                    Box(r, new Vector3(-0.38f + i * 0.13f, 0.62f + row * 0.22f, -0.445f), new Vector3(0.09f, 0.14f, 0.05f), Solid(Color.FromHsv((float)rnd.NextDouble(), 0.6f, 0.7f), 0.5f));
            Box(r, new Vector3(-0.12f, 0.54f + row * 0.22f, -0.45f), new Vector3(0.64f, 0.008f, 0.06f), shelf);
        }
        Box(r, new Vector3(-0.12f, 1.12f, -0.49f), new Vector3(0.66f, 1.2f, 0.01f), Glass);
        var frame = Solid(new Color(0.12f, 0.12f, 0.13f), 0.5f, 0.3f);
        Box(r, new Vector3(-0.12f, 1.74f, -0.45f), new Vector3(0.74f, 0.04f, 0.1f), frame);
        Box(r, new Vector3(-0.12f, 0.5f, -0.45f), new Vector3(0.74f, 0.04f, 0.1f), frame);
        foreach (float x in new[] { -0.47f, 0.23f }) Box(r, new Vector3(x, 1.12f, -0.45f), new Vector3(0.04f, 1.2f, 0.1f), frame);
        RB(r, new Vector3(0.36f, 1.2f, -0.405f), new Vector3(0.18f, 0.5f, 0.02f), 0.01f, Dark);
        for (int i = 0; i < 9; i++) Box(r, new Vector3(0.33f + (i % 3) * 0.035f, 1.3f - (i / 3) * 0.04f, -0.418f), new Vector3(0.025f, 0.025f, 0.008f), Solid(new Color(0.8f, 0.8f, 0.8f), 0.4f));
        Box(r, new Vector3(0.36f, 1.05f, -0.418f), new Vector3(0.02f, 0.06f, 0.008f), Solid(new Color(0.1f, 0.1f, 0.1f)));
        Box(r, new Vector3(-0.12f, 0.28f, -0.41f), new Vector3(0.6f, 0.18f, 0.02f), Dark);
    }

    /// <summary>A single bed: steel frame, mattress, sheet, pillow, a folded blanket.</summary>
    static void Bed(Node3D r)
    {
        var frame = Steel(new Color(0.35f, 0.37f, 0.4f));
        RB(r, new Vector3(0, 0.3f, 0), new Vector3(1.0f, 0.08f, 2.0f), 0.02f, frame);
        foreach (float x in new[] { -0.47f, 0.47f }) foreach (float z in new[] { -0.97f, 0.97f })
                Box(r, new Vector3(x, 0.17f, z), new Vector3(0.04f, 0.34f, 0.04f), frame);
        Box(r, new Vector3(0, 0.6f, 0.98f), new Vector3(1.0f, 0.5f, 0.04f), frame);
        RB(r, new Vector3(0, 0.422f, 0), new Vector3(0.94f, 0.16f, 1.92f), 0.05f, Solid(new Color(0.88f, 0.88f, 0.85f), 0.9f));
        RB(r, new Vector3(0, 0.53f, 0.72f), new Vector3(0.6f, 0.1f, 0.34f), 0.05f, Solid(new Color(0.95f, 0.95f, 0.93f), 0.9f));
        RB(r, new Vector3(0, 0.52f, -0.35f), new Vector3(0.96f, 0.06f, 1.05f), 0.03f, ScpcbD.Annex.AnnexKit.Mat("cloth.jpg"), new Vector3(0, 0, 0), 1.5f);
    }

    /// <summary>A wooden bookcase full of books.</summary>
    static void Bookcase(Node3D r)
    {
        var wood = Wood;
        RB(r, new Vector3(0, 1.0f, 0.125f), new Vector3(0.96f, 1.98f, 0.03f), 0.005f, wood); // back, between the sides
        foreach (float x in new[] { -0.49f, 0.49f }) RB(r, new Vector3(x, 1.0f, 0), new Vector3(0.03f, 2.0f, 0.3f), 0.005f, wood);
        var rnd = new System.Random(21);
        for (int k = 0; k < 5; k++)
        {
            float y = 0.05f + k * 0.4f;
            RB(r, new Vector3(0, y, -0.005f), new Vector3(0.95f, 0.03f, 0.27f), 0.005f, wood); // shelves recessed between the sides
            if (k == 4) break;
            float x = -0.46f;
            while (x < 0.42f)
            {
                float w = 0.025f + (float)rnd.NextDouble() * 0.035f, h = 0.22f + (float)rnd.NextDouble() * 0.12f;
                if (rnd.Next(12) == 0) { x += 0.08f; continue; }
                RB(r, new Vector3(x + w / 2, y + 0.015f + h / 2, 0.02f), new Vector3(w, h, 0.2f), 0.004f,
                    Solid(Color.FromHsv((float)rnd.NextDouble(), 0.45f, 0.25f + (float)rnd.NextDouble() * 0.35f), 0.8f));
                x += w + 0.004f;
            }
        }
        RB(r, new Vector3(0, 1.99f, 0), new Vector3(1.02f, 0.03f, 0.32f), 0.005f, wood);
    }

    static ShaderMaterial? _chess;
    /// <summary>A small table with a chessboard and a game in progress.</summary>
    static void ChessTable(Node3D r)
    {
        var wood = Wood;
        RB(r, new Vector3(0, 0.72f, 0), new Vector3(0.8f, 0.04f, 0.8f), 0.01f, wood);
        foreach (float x in new[] { -0.33f, 0.33f }) foreach (float z in new[] { -0.33f, 0.33f })
                Cyl(r, new Vector3(x, 0.35f, z), 0.025f, 0.7f, wood, null, 10, 0.02f);
        _chess ??= new ShaderMaterial { Shader = new Shader { Code = @"shader_type spatial;
void fragment(){ vec2 c = floor(UV * 8.0); float k = mod(c.x + c.y, 2.0); ALBEDO = mix(vec3(0.85, 0.8, 0.68), vec3(0.18, 0.12, 0.08), k); ROUGHNESS = 0.9; SPECULAR = 0.2; }" } };
        Inst(new PlaneMesh { Size = new Vector2(0.48f, 0.48f) }, _chess, r, new Vector3(0, 0.742f, 0));
        var white = Solid(new Color(0.9f, 0.88f, 0.82f), 0.3f); var black = Solid(new Color(0.1f, 0.08f, 0.08f), 0.3f);
        var rnd = new System.Random(7);
        var used = new HashSet<int>();
        for (int i = 0; i < 18; i++)
        {
            int sx = rnd.Next(8), sz = rnd.Next(8);
            if (!used.Add(sx * 8 + sz)) continue; // one piece per square
            var p = new Vector3(-0.21f + sx * 0.06f, 0.744f, -0.21f + sz * 0.06f);
            bool tall = rnd.Next(4) == 0;
            Inst(Lathe(tall
                ? new[] { new Vector2(0, 0), new Vector2(0.018f, 0), new Vector2(0.016f, 0.01f), new Vector2(0.008f, 0.03f), new Vector2(0.011f, 0.05f), new Vector2(0.006f, 0.062f), new Vector2(0, 0.068f) }
                : new[] { new Vector2(0, 0), new Vector2(0.015f, 0), new Vector2(0.013f, 0.008f), new Vector2(0.006f, 0.02f), new Vector2(0.009f, 0.03f), new Vector2(0, 0.036f) }, 12),
                i % 2 == 0 ? white : black, r, p);
        }
    }

    /// <summary>A ceiling light fixture: steel housing, a glowing diffuser (HCZ: in a wire cage).</summary>
    static void Fixture(Node3D r, bool cage)
    {
        RB(r, new Vector3(0, -0.04f, 0), new Vector3(0.36f, 0.08f, 1.24f), 0.01f, Steel(new Color(0.75f, 0.76f, 0.78f)));
        Box(r, new Vector3(0, -0.085f, 0), new Vector3(0.28f, 0.01f, 1.16f), Solid(new Color(1f, 0.98f, 0.92f), 0.6f, 0, 2.2f));
        if (!cage) return;
        var wire = Solid(new Color(0.25f, 0.25f, 0.27f), 0.4f, 0.7f);
        for (int i = 0; i < 7; i++) Box(r, new Vector3(0, -0.13f, -0.6f + i * 0.2f), new Vector3(0.36f, 0.008f, 0.008f), wire);
        foreach (float x in new[] { -0.17f, 0.17f }) Box(r, new Vector3(x, -0.11f, 0), new Vector3(0.008f, 0.05f, 1.24f), wire);
    }

    static void Vent(Node3D r)
    {
        Box(r, Vector3.Zero, new Vector3(0.6f, 0.4f, 0.03f), Steel(new Color(0.6f, 0.62f, 0.64f)));
        for (int i = 0; i < 8; i++) Box(r, new Vector3(0, -0.16f + i * 0.045f, -0.017f), new Vector3(0.54f, 0.012f, 0.012f), Dark, new Vector3(35, 0, 0));
    }

    /// <summary>A wall-mounted breaker box with a hinged lid and a big switch.</summary>
    static void BreakerBox(Node3D r) => BreakerBox(r, true);

    /// <summary>A wall breaker / disconnect box (panel face toward -z, back on the wall at +z). With a side lever
    /// (user 2026-12-13: "a side lever like normal breaker boxes"): a hub on the +x side and a handle with a red grip,
    /// in a node named "Handle" that turns about x: up = ON, down = OFF (see <see cref="SetBreaker"/>). Without one
    /// ("breakerbox_plain") the box is only the housing for a CB lever placed beside it.</summary>
    public static void BreakerBox(Node3D r, bool lever)
    {
        var body = Steel(new Color(0.55f, 0.58f, 0.52f));
        RB(r, new Vector3(0, 0, 0.06f), new Vector3(0.45f, 0.6f, 0.12f), 0.01f, body);
        // the door: a slightly lighter panel proud of the box, two hinges on the left, a latch on the right
        Box(r, new Vector3(0, 0, -0.004f), new Vector3(0.4f, 0.55f, 0.01f), Steel(new Color(0.6f, 0.63f, 0.57f)));
        foreach (float y in new[] { -0.19f, 0.19f }) Cyl(r, new Vector3(-0.205f, y, -0.006f), 0.009f, 0.06f, Dark, null, 8);
        Box(r, new Vector3(0.16f, 0, -0.012f), new Vector3(0.025f, 0.07f, 0.008f), Dark);
        Box(r, new Vector3(0, 0.12f, -0.0115f), new Vector3(0.3f, 0.12f, 0.005f), Tex("hazard.png", 0.5f, 0.6f));
        // louvres along the bottom of the door
        for (int i = 0; i < 4; i++) Box(r, new Vector3(0, -0.2f + i * 0.025f, -0.0105f), new Vector3(0.22f, 0.008f, 0.004f), Dark);
        // conduit out of the top into the wall
        Cyl(r, new Vector3(0, 0.33f, 0.07f), 0.022f, 0.08f, Steel(new Color(0.5f, 0.5f, 0.5f)), null, 10);
        if (!lever) return;
        // the side lever: a round boss on the +x side, the handle on a pivot in front of it
        var side = new Vector3(0.225f, 0, 0.05f);
        Cyl(r, side + new Vector3(0.012f, 0, 0), 0.045f, 0.024f, Dark, new Vector3(0, 0, 90), 16);
        // ON / OFF bands painted on the side, above and below the boss
        Box(r, new Vector3(0.2265f, 0.12f, 0.05f), new Vector3(0.004f, 0.05f, 0.07f), Solid(new Color(0.15f, 0.6f, 0.2f), 0.6f));
        Box(r, new Vector3(0.2265f, -0.12f, 0.05f), new Vector3(0.004f, 0.05f, 0.07f), Solid(new Color(0.75f, 0.12f, 0.1f), 0.6f));
        var h = new Node3D { Name = "Handle", Position = side + new Vector3(0.034f, 0, 0) };
        r.AddChild(h);
        Cyl(h, Vector3.Zero, 0.03f, 0.022f, Steel(new Color(0.4f, 0.4f, 0.42f)), new Vector3(0, 0, 90), 14);
        Box(h, new Vector3(0, 0.1f, 0), new Vector3(0.02f, 0.2f, 0.03f), Steel(new Color(0.42f, 0.42f, 0.44f)));
        Cyl(h, new Vector3(0, 0.215f, 0), 0.02f, 0.09f, Solid(new Color(0.7f, 0.1f, 0.08f), 0.55f), null, 12);
        h.RotationDegrees = new Vector3(BreakerOn, 0, 0);
    }

    /// <summary>Handle angles about x (up and leaning out from the wall = ON, down = OFF).</summary>
    public const float BreakerOn = -25f, BreakerOff = -155f;

    /// <summary>Throws a breaker box's side lever (a short swing; does nothing to a plain box).</summary>
    public static void SetBreaker(Node3D box, bool on, bool instant = false)
    {
        if (box.FindChild("Handle", true, false) is not Node3D h) return;
        float to = on ? BreakerOn : BreakerOff;
        if (instant || !h.IsInsideTree()) { h.RotationDegrees = new Vector3(to, 0, 0); return; }
        h.CreateTween().TweenProperty(h, "rotation_degrees:x", to, 0.18f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    /// <summary>A run of pipes along x at a height (HCZ ceilings), with brackets.</summary>
    public static Node3D Pipes(float length, int count, float spacing = 0.22f)
    {
        var r = new Node3D();
        var m = Tex("rust.png", 3f, 0.6f, 0.5f, new Color(0.6f, 0.58f, 0.55f));
        for (int i = 0; i < count; i++)
            Cyl(r, new Vector3(0, 0, i * spacing), 0.06f + (i % 2) * 0.025f, length, m, new Vector3(0, 0, 90), 12);
        for (float x = -length / 2 + 0.5f; x < length / 2; x += 2.2f)
            Box(r, new Vector3(x, 0.09f, (count - 1) * spacing / 2), new Vector3(0.05f, 0.05f, count * spacing + 0.1f), Dark);
        return r;
    }
}
