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
    static MeshInstance3D RB(Node3D r, Vector3 c, Vector3 s, float rad, Material m, Vector3? rot = null, float uv = 1f) =>
        Inst(AnnexMeshX.RoundBox(s, rad, 3, uv), m, r, c, rot);

    static readonly Dictionary<Color, StandardMaterial3D> SteelCache = new();
    /// <summary>Painted steel: CB's metal.jpg, tinted, with a metallic sheen.</summary>
    static Material Steel(Color? tint = null)
    {
        var c = tint ?? new Color(0.72f, 0.74f, 0.77f);
        if (SteelCache.TryGetValue(c, out var m)) return m;
        m = new StandardMaterial3D
        {
            AlbedoTexture = ScpcbD.World.TextureCache.Load(ScpcbD.Core.GamePaths.Resolve(@"GFX\map\metal.jpg")),
            AlbedoColor = c.Lightened(0.25f), Roughness = 0.45f, Metallic = 0.45f, Uv1Scale = new Vector3(2, 2, 1),
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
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
        Box(r, new Vector3(-0.15f, 0.45f, 0.36f), new Vector3(1.2f, 0.5f, 0.015f), Steel(new Color(0.55f, 0.57f, 0.6f)));
    }

    /// <summary>A control console: a sloped panel of buttons, toggles and lamps, a CRT, a keyboard tray.</summary>
    static void Console(Node3D r)
    {
        var body = Steel(new Color(0.48f, 0.52f, 0.5f));
        RB(r, new Vector3(0, 0.45f, 0.05f), new Vector3(1.8f, 0.9f, 0.7f), 0.02f, body);
        RB(r, new Vector3(0, 0.98f, -0.05f), new Vector3(1.8f, 0.06f, 0.62f), 0.02f, body, new Vector3(-18, 0, 0));
        // sloped panel: buttons in rows, lamps
        var rnd = new System.Random(5);
        for (int row = 0; row < 3; row++)
            for (int i = 0; i < 9; i++)
            {
                var p = new Vector3(-0.75f + i * 0.17f, 1.03f + row * 0.05f, -0.2f + row * 0.15f);
                if ((i + row) % 3 == 0)
                    Ball(r, p, 0.018f, Solid(rnd.Next(3) switch { 0 => new Color(1f, 0.2f, 0.1f), 1 => new Color(0.2f, 1f, 0.3f), _ => new Color(1f, 0.8f, 0.2f) }, 0.3f, 0, 2.5f));
                else
                    Cyl(r, p, 0.02f, 0.02f, Solid(rnd.Next(2) == 0 ? new Color(0.15f, 0.15f, 0.15f) : new Color(0.7f, 0.1f, 0.08f), 0.4f), new Vector3(-18, 0, 0), 12);
            }
        // a small CRT monitor on the back of the console
        RB(r, new Vector3(0.55f, 1.25f, 0.2f), new Vector3(0.42f, 0.36f, 0.38f), 0.03f, Solid(new Color(0.75f, 0.73f, 0.68f), 0.5f));
        Box(r, new Vector3(0.55f, 1.26f, 0.004f), new Vector3(0.32f, 0.25f, 0.01f), AnnexMeshX.CrtStatic());
        // keyboard tray
        RB(r, new Vector3(-0.3f, 0.78f, -0.4f), new Vector3(0.6f, 0.03f, 0.22f), 0.01f, Dark);
        for (int i = 0; i < 4; i++) Box(r, new Vector3(-0.3f, 0.8f, -0.46f + i * 0.04f), new Vector3(0.52f, 0.012f, 0.03f), Solid(new Color(0.75f, 0.74f, 0.7f), 0.5f));
        // kick plate and vents
        Box(r, new Vector3(0, 0.06f, -0.3f), new Vector3(1.78f, 0.12f, 0.02f), Dark);
        for (int i = 0; i < 6; i++) Box(r, new Vector3(-0.6f + i * 0.24f, 0.45f, -0.302f), new Vector3(0.16f, 0.02f, 0.01f), Dark);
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
        RB(r, new Vector3(0, 0.95f, 0), new Vector3(1.0f, 1.9f, 0.8f), 0.03f, Solid(new Color(0.55f, 0.08f, 0.08f), 0.4f, 0.4f));
        Box(r, new Vector3(-0.12f, 1.12f, -0.38f), new Vector3(0.66f, 1.2f, 0.04f), Solid(new Color(0.85f, 0.9f, 0.95f), 0.3f, 0, 0.6f));
        var rnd = new System.Random(11);
        for (int row = 0; row < 5; row++)
            for (int i = 0; i < 5; i++)
            {
                bool empty = rnd.Next(4) == 0;
                if (!empty) Box(r, new Vector3(-0.38f + i * 0.13f, 0.62f + row * 0.22f, -0.37f), new Vector3(0.09f, 0.14f, 0.05f), Solid(Color.FromHsv((float)rnd.NextDouble(), 0.7f, 0.85f), 0.5f));
                Box(r, new Vector3(-0.12f, 0.54f + row * 0.22f, -0.375f), new Vector3(0.66f, 0.008f, 0.06f), Solid(new Color(0.6f, 0.6f, 0.6f), 0.3f, 0.8f));
            }
        Box(r, new Vector3(-0.12f, 1.12f, -0.405f), new Vector3(0.68f, 1.22f, 0.01f), Glass);
        RB(r, new Vector3(0.36f, 1.2f, -0.4f), new Vector3(0.18f, 0.5f, 0.02f), 0.01f, Dark);
        for (int i = 0; i < 9; i++) Box(r, new Vector3(0.33f + (i % 3) * 0.035f, 1.3f - (i / 3) * 0.04f, -0.413f), new Vector3(0.025f, 0.025f, 0.008f), Solid(new Color(0.8f, 0.8f, 0.8f), 0.4f));
        Box(r, new Vector3(0.36f, 1.05f, -0.413f), new Vector3(0.02f, 0.06f, 0.008f), Solid(new Color(0.1f, 0.1f, 0.1f)));
        Box(r, new Vector3(-0.12f, 0.28f, -0.405f), new Vector3(0.6f, 0.18f, 0.02f), Dark);
    }

    /// <summary>A single bed: steel frame, mattress, sheet, pillow, a folded blanket.</summary>
    static void Bed(Node3D r)
    {
        var frame = Steel(new Color(0.35f, 0.37f, 0.4f));
        RB(r, new Vector3(0, 0.3f, 0), new Vector3(1.0f, 0.08f, 2.0f), 0.02f, frame);
        foreach (float x in new[] { -0.47f, 0.47f }) foreach (float z in new[] { -0.97f, 0.97f })
                Box(r, new Vector3(x, 0.17f, z), new Vector3(0.04f, 0.34f, 0.04f), frame);
        Box(r, new Vector3(0, 0.6f, 0.98f), new Vector3(1.0f, 0.5f, 0.04f), frame);
        RB(r, new Vector3(0, 0.42f, 0), new Vector3(0.94f, 0.16f, 1.92f), 0.05f, Solid(new Color(0.88f, 0.88f, 0.85f), 0.9f));
        RB(r, new Vector3(0, 0.53f, 0.72f), new Vector3(0.6f, 0.1f, 0.34f), 0.05f, Solid(new Color(0.95f, 0.95f, 0.93f), 0.9f));
        RB(r, new Vector3(0, 0.52f, -0.35f), new Vector3(0.96f, 0.06f, 1.05f), 0.03f, ScpcbD.Annex.AnnexKit.Mat("cloth.jpg"), new Vector3(0, 0, 0), 1.5f);
    }

    /// <summary>A wooden bookcase full of books.</summary>
    static void Bookcase(Node3D r)
    {
        var wood = Wood;
        RB(r, new Vector3(0, 1.0f, 0.13f), new Vector3(1.0f, 2.0f, 0.04f), 0.005f, wood);
        foreach (float x in new[] { -0.49f, 0.49f }) RB(r, new Vector3(x, 1.0f, 0), new Vector3(0.03f, 2.0f, 0.3f), 0.005f, wood);
        var rnd = new System.Random(21);
        for (int k = 0; k < 5; k++)
        {
            float y = 0.05f + k * 0.4f;
            RB(r, new Vector3(0, y, 0), new Vector3(0.96f, 0.03f, 0.3f), 0.005f, wood);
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
void fragment(){ vec2 c = floor(UV * 8.0); float k = mod(c.x + c.y, 2.0); ALBEDO = mix(vec3(0.85, 0.8, 0.68), vec3(0.18, 0.12, 0.08), k); ROUGHNESS = 0.35; }" } };
        Inst(new PlaneMesh { Size = new Vector2(0.48f, 0.48f) }, _chess, r, new Vector3(0, 0.742f, 0));
        var white = Solid(new Color(0.9f, 0.88f, 0.82f), 0.3f); var black = Solid(new Color(0.1f, 0.08f, 0.08f), 0.3f);
        var rnd = new System.Random(7);
        for (int i = 0; i < 18; i++)
        {
            int sx = rnd.Next(8), sz = rnd.Next(8);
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
    static void BreakerBox(Node3D r)
    {
        RB(r, new Vector3(0, 0, 0.06f), new Vector3(0.45f, 0.6f, 0.12f), 0.01f, Steel(new Color(0.55f, 0.58f, 0.52f)));
        Box(r, new Vector3(0, 0, -0.002f), new Vector3(0.4f, 0.55f, 0.01f), Steel(new Color(0.6f, 0.63f, 0.57f)));
        Box(r, new Vector3(0, 0.12f, -0.012f), new Vector3(0.3f, 0.12f, 0.005f), Tex("hazard.png", 0.5f, 0.6f));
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
