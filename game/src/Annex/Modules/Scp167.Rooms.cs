using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Annex;

// The look of it, from the article (user 2026-12-28: "model the outside and inside of scp-167 more according to lore").
// Outside: the station the researchers keep in front of it. The camera that filmed someone going in without twine (document 08), the search
// teams' line on its drum, the survey, and the crates of addendum 03, which wanted it for a storeroom.
// Inside: one moulding, every corner rounded; what the first few rooms have from being walked in; "red dots or other markers" beside the way
// back; and what's been left there: the teams' things near the door, then what has blown in from somewhere, then older things, then later ones.
public sealed partial class Scp167
{
    void Station()
    {
        float hw = Width / 2; var yellow = AnnexMesh.Solid(new Color(0.62f, 0.5f, 0.08f), 0.9f);
        for (int i = 0; i < 15; i++) Kit.Box(new Vector3(-5.18f + i * 0.74f, 0.0015f, 3.12f), new Vector3(0.5f, 0.007f, 0.07f), yellow, 1f, false);
        foreach (int s in new[] { -1, 1 }) Kit.Light(new Vector3(s * 5.75f, 3.6f, 8.6f), new Color(0.94f, 0.96f, 1f), 1.1f, 8f);
        // the camera
        var cam = Model("camera167", new Vector3(-1.75f, 0, 1.55f), 30); Kit.Collider(new Vector3(-1.75f, 0.8f, 1.55f), new Vector3(0.3f, 1.6f, 0.3f)); ClickBox(new Vector3(-1.75f, 1.5f, 1.55f), new Vector3(0.14f, 0.16f, 0.22f), 2.1f, () => Say("There's a tape in it still. Somebody in a white coat goes up to the door, holds up two empty hands to the camera, and grins. The other nine days are of a door.", 8), null, 30);
        Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(-hw + 0.42f, 0.78f, 2.97f), 90, 1f, false);
        // the line: as much of it as anybody has asked for
        Model("reel167", new Vector3(2.35f, 0, 3.72f), 0); Kit.Collider(new Vector3(2.35f, 0.5f, 3.72f), new Vector3(1.0f, 1.0f, 0.78f)); AnnexMesh.Tube(Root, new[] { new Vector3(2.2f, 0.345f, 3.8f), new Vector3(1.9f, 0.08f, 4.2f), new Vector3(1.5f, 0.007f, 4.3f), new Vector3(0.85f, 0.007f, 4.18f), new Vector3(0.5f, 0.007f, 4.42f), new Vector3(0.42f, 0.007f, 4.64f) }, _ => 0.0062f, Rope, 40, 7, true);
        ClickBox(new Vector3(2.35f, 0.62f, 3.72f), new Vector3(0.45f, 0.42f, 0.42f), 2.3f, () =>
        {
            var ball = Inv.Slots.FirstOrDefault(s => s?.Data.TempName == TwineT); if (ball == null) { Say("Four kilometres of twine. A search team walked to the far end of it and called. Then they wound it back.", 6); return; }
            if (ball.Data.State <= 0) { Say("Your ball's full. It wouldn't take another turn.", 3); return; } if (Of(Player) is { Tie: not null }) { Say("Your line's still tied, in there. Wind that in first.", 4); return; } ball.Data.State = 0; Sound(AnnexMesh.AssetPath("stick157.wav"), new Vector3(2.35f, 0.6f, 3.72f), 5); Say("You wind the ball full again off the search team's drum.", 4);
        });
        Model("ladder167", new Vector3(-3.35f, 0, 3.27f), 0); Kit.Collider(new Vector3(-3.35f, 1f, 3.5f), new Vector3(0.45f, 2f, 0.5f));
        Model("lamp167", new Vector3(5.55f, 0, 1.0f), 150); Kit.Collider(new Vector3(5.55f, 0.8f, 1.0f), new Vector3(0.4f, 1.6f, 0.4f)); Model("lamp167", new Vector3(-5.5f, 0, 0.95f), 210); Kit.Collider(new Vector3(-5.5f, 0.8f, 0.95f), new Vector3(0.4f, 1.6f, 0.4f));
        Model("crates167", new Vector3(6.0f, 0, 5.75f), 90); Kit.Collider(new Vector3(6.0f, 0.52f, 5.75f), new Vector3(0.72f, 1.04f, 0.88f)); ClickBox(new Vector3(6.0f, 0.55f, 5.75f), new Vector3(0.4f, 0.55f, 0.46f), 2.1f, () => Say("\"ADDENDUM 03. STORAGE TRIAL, 1 OF 3.\" Two of them are in there already, in the first room. Nobody has been keen to put them any further.", 7));
        WallMount(Kit.Plate("ROOMS IN / ROOMS OUT\n15 / 15\n31 / 31\n112 / 112\n41 /", new Vector3(3.5f, 1.75f, WallT + 0.014f), 0, 0.8f, AnnexPlates.Style.White), "167 log");
    }

    // ---------------------------------------------------------------- a room: the mould it came out of

    const float Round = 0.11f; static ArrayMesh? _coveL, _coveM, _coveT, _coveV; static ImageTexture? _tread;
    static ImageTexture Tread()
    {
        if (_tread != null) return _tread; const int W = 96, L = 256; var im = Image.CreateEmpty(W, L, false, Image.Format.Rgba8); var g = new FastNoiseLite { Seed = 31, Frequency = 0.035f, FractalOctaves = 4 }; var s = new FastNoiseLite { Seed = 8, Frequency = 0.11f };
        for (int y = 0; y < L; y++) for (int x = 0; x < W; x++) { float u = Mathf.Abs((x + 0.5f) / W * 2 - 1), e = 1 - Mathf.SmoothStep(0.25f, 0.95f, u + 0.5f * g.GetNoise2D(x * 1.5f, y * 1.5f)), end = Mathf.SmoothStep(0, 0.12f, (y + 0.5f) / L); float a = e * end * (0.55f + 0.6f * g.GetNoise2D(x * 2.6f, y * 1.9f)) + e * end * (s.GetNoise2D(x * 0.7f, y * 0.12f) > 0.42f ? 0.35f : 0); im.SetPixel(x, y, new Color(0.2f, 0.185f, 0.165f, Mathf.Clamp(a, 0, 1))); }
        im.GenerateMipmaps(); return _tread = ImageTexture.CreateFromImage(im);
    }
    static StandardMaterial3D? _pen, _tape;
    /// <summary>What a shell has over its flat walls. "side": the wall's own frame, the wall at z -In.</summary>
    static void Trim(Cell c, Node3D side, int d)
    {
        var p = AnnexModels20d.Plastic; float far = DW / 2 + 0.07f; _coveL ??= AnnexModels20e.Cove(In - far, Round); _coveM ??= AnnexModels20e.Cove(far * 2, Round); _coveT ??= AnnexModels20e.Cove(In * 2, Round); _coveV ??= AnnexModels20e.Cove(9.76f, Round);
        void M(Node3D under, Mesh m, Vector3 at, Vector3 rot) => under.AddChild(new MeshInstance3D { Mesh = m, MaterialOverride = p, Position = at, RotationDegrees = rot, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        M(side, _coveL, new Vector3(-In, 0, -In), default); M(side, _coveL, new Vector3(far, 0, -In), default); M(c.Plug[d], _coveM, new Vector3(-far, 0, -In), default); M(side, _coveT, new Vector3(-In, 9.76f, -In), new Vector3(90, 0, 0)); M(side, _coveV, new Vector3(In, 0, -In), new Vector3(0, 0, 90));
        // the doorway: a rolled edge, as on something poured
        var k = c.Dark[d]; const float X = DW / 2 + 0.02f, R = 0.045f; foreach (int s in new[] { -1, 1 }) { k.AddChild(new MeshInstance3D { Mesh = _lipV ??= new CylinderMesh { TopRadius = R, BottomRadius = R, Height = DH + 0.02f, RadialSegments = 20, Rings = 1, CapTop = false, CapBottom = false }, MaterialOverride = p, Position = new Vector3(s * X, (DH + 0.02f) / 2, 0) }); k.AddChild(new MeshInstance3D { Mesh = _lipB ??= new SphereMesh { Radius = R, Height = R * 2, RadialSegments = 20, Rings = 10 }, MaterialOverride = p, Position = new Vector3(s * X, DH + 0.02f, 0) }); } k.AddChild(new MeshInstance3D { Mesh = _lipH ??= new CylinderMesh { TopRadius = R, BottomRadius = R, Height = 2 * X, RadialSegments = 20, Rings = 1, CapTop = false, CapBottom = false }, MaterialOverride = p, Position = new Vector3(0, DH + 0.02f, 0), RotationDegrees = new Vector3(0, 0, 90) });
        // trodden
        c.Worn ??= new StandardMaterial3D { AlbedoTexture = Tread(), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.9f, MetallicSpecular = 0.1f }; k.AddChild(new MeshInstance3D { Mesh = _way ??= new QuadMesh { Size = new Vector2(1.7f, In + 0.5f) }, MaterialOverride = c.Worn, Position = new Vector3(0, 0.0045f + d * 0.0005f, (In - 0.5f) / 2), RotationDegrees = new Vector3(-90, 180, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }
    static CylinderMesh? _lipV, _lipH; static SphereMesh? _lipB; static QuadMesh? _way;

    /// <summary>The marks by the way back: whoever was here first had their dots, and those after them had whatever was in their pockets.</summary>
    static void Marks(Cell c)
    {
        _pen ??= AnnexMesh.Solid(new Color(0.06f, 0.08f, 0.3f), 0.8f); _tape ??= AnnexMesh.Solid(new Color(0.72f, 0.58f, 0.08f), 0.8f); const float Z = -In + 0.0125f; Node3D New() { var n = new Node3D { Visible = false }; c.Dot.AddChild(n); return n; }
        void Bar(Node3D n, Vector2 a, Vector2 b, float w, Material m, float z = 0) { var v = b - a; n.AddChild(new MeshInstance3D { Mesh = new CapsuleMesh { Radius = w, Height = v.Length() + 2 * w, RadialSegments = 12, Rings = 4 }, MaterialOverride = m, Position = new Vector3((a.X + b.X) / 2, (a.Y + b.Y) / 2, Z + z), Scale = new Vector3(1, 1, 0.12f / Mathf.Max(w, 0.01f) * 0.01f), Rotation = new Vector3(0, 0, Mathf.Atan2(v.Y, v.X) - Mathf.Pi / 2) }); }
        void Blob(Node3D n, Vector2 at, float r, float sy = 1) => n.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r, Height = 0.003f, RadialSegments = 22 }, MaterialOverride = Red, Position = new Vector3(at.X, at.Y, Z + 0.003f), RotationDegrees = new Vector3(90, 0, 0), Scale = new Vector3(1, 1, sy) });
        var dot = New(); Blob(dot, new(1.06f, 1.5f), 0.085f); Bar(dot, new(1.075f, 1.44f), new(1.075f, 1.29f), 0.006f, Red);
        var arrow = New(); Bar(arrow, new(1.42f, 1.46f), new(1.0f, 1.44f), 0.016f, Red); Bar(arrow, new(1.0f, 1.44f), new(1.13f, 1.56f), 0.015f, Red); Bar(arrow, new(1.0f, 1.44f), new(1.12f, 1.33f), 0.015f, Red); Bar(arrow, new(1.3f, 1.44f), new(1.3f, 1.35f), 0.005f, Red);
        var hand = New(); Blob(hand, new(1.12f, 1.42f), 0.045f, 1.15f); foreach (var (x, y, a) in new[] { (-0.034f, 0.115f, 0.16f), (-0.011f, 0.13f, 0.04f), (0.013f, 0.125f, -0.06f), (0.036f, 0.105f, -0.2f) }) Bar(hand, new(1.12f + x * 0.95f, 1.42f + 0.052f), new(1.12f + x * 1.25f, 1.42f + y), 0.0095f, Red); Bar(hand, new(1.12f - 0.044f, 1.415f), new(1.12f - 0.085f, 1.455f), 0.0105f, Red); Bar(hand, new(1.13f, 1.37f), new(1.132f, 1.2f), 0.004f, Red);
        var tally = New(); for (int i = 0; i < 4; i++) Bar(tally, new(1.0f + i * 0.04f, 1.36f), new(1.008f + i * 0.04f, 1.5f), 0.004f, _pen); Bar(tally, new(0.975f, 1.39f), new(1.155f, 1.475f), 0.004f, _pen); for (int i = 0; i < 2; i++) Bar(tally, new(1.22f + i * 0.04f, 1.36f), new(1.226f + i * 0.04f, 1.5f), 0.004f, _pen);
        var tape = New(); foreach (int s in new[] { -1, 1 }) tape.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.3f, 0.048f, 0.002f) }, MaterialOverride = _tape, Position = new Vector3(1.1f, 1.45f, Z + (s > 0 ? 0.005f : 0)), RotationDegrees = new Vector3(0, 0, s * 44) }); c.Marks = new[] { dot, arrow, hand, tally, tape };
    }

    // ---------------------------------------------------------------- a room: what's been left in it

    static readonly Vector3[] Corner = { new(-1, 0, -1), new(1, 0, -1), new(1, 0, 1), new(-1, 0, 1) };
    /// <summary>What a room has lying in its corners, from its key (so it's the same for everybody and every time) and how far in it is.</summary>
    static List<(string model, int corner, float yaw, float dx, float dz)> Leavings(int key, int depth)
    {
        var l = new List<(string, int, float, float, float)>(); if (depth == 0) { l.Add(("crates167", 3, 200, 0, 0)); l.Add(("lamp167", 2, 45, 0.1f, 0.1f)); l.Add(("left167_bag", 0, 120, 0, 0)); return l; }
        uint h = (uint)key * 2654435761u; float R() { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return h % 10007 / 10007f; } for (int i = 0; i < 4; i++) R(); var pool = new List<string>(); if (depth <= 5) pool.AddRange(AnnexModels20e.Lab); if (depth is >= 3 and <= 12) pool.AddRange(AnnexModels20e.Wild); if (depth >= 5) pool.AddRange(AnnexModels20e.Old); if (depth >= 9) pool.AddRange(AnnexModels20e.Late);
        int n = R() is var q && q < 0.42f ? 0 : q < 0.9f ? 1 : 2, at = (int)(R() * 4); for (int i = 0; i < n; i++) { int k = (int)(R() * pool.Count); string m = pool[k]; pool.RemoveAt(k); int co = (at + i * 2) % 4; float yaw = m is "chair" ? Mathf.RadToDeg(Mathf.Atan2(-Corner[co].X, -Corner[co].Z)) : m is "coat" or "boots" or "sandals" ? 90 * (int)(R() * 4) : R() * 360; l.Add(("left167_" + m, co, yaw, (R() - 0.5f) * 0.5f, (R() - 0.5f) * 0.5f)); } return l;
    }
    void Dress(Cell c, int key, int depth, int back)
    {
        if (c.Dressed == key && c.Dress != null) return; c.Dress?.QueueFree(); c.Dressed = key; var r = c.Dress = new Node3D(); c.N.AddChild(r); c.Worn!.AlbedoColor = new Color(1, 1, 1, Mathf.Max(0, 0.4f - 0.08f * depth)); int mk = new[] { 0, 0, 0, 1, 2, 3, 4 }[key % 7]; for (int i = 0; i < c.Marks.Length; i++) c.Marks[i].Visible = i == mk;
        foreach (var (m, co, yaw, dx, dz) in Leavings(key, depth))
        {
            if (AnnexModels.Make(m) is not { } n) continue; r.AddChild(n); n.Position = Corner[co] * 3.75f + new Vector3(dx, 0, dz); n.RotationDegrees = new Vector3(0, yaw, 0); Vector3? box = m switch { "crates167" => new Vector3(0.88f, 1.04f, 0.72f), "lamp167" => new Vector3(0.4f, 1.6f, 0.4f), "left167_chair" => new Vector3(0.43f, 0.46f, 0.43f), "left167_stool" => new Vector3(0.38f, 0.45f, 0.34f), _ => null }; if (box is not { } b) continue; var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 }; body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = b }, Position = new Vector3(0, b.Y / 2, 0) }); n.AddChild(body);
        }
    }
    static void Undress(Cell c) { c.Dress?.QueueFree(); c.Dress = null; c.Dressed = -1; }
    /// <summary>What there is to say about it, the first time in. Later, and further in, there's less.</summary>
    static string? Remark(string m) => m switch
    {
        "left167_boots" => "A pair of boots, side by side, toes to the wall. The laces are tied.", "left167_coat" => "A white coat, folded, with a pass on it. The photograph is of nobody you've seen.", "left167_chair" => "A wooden chair, facing into the corner.", "left167_leaves" => "Dead leaves, in the corner. They're damp. There's no draught.", "left167_branch" => "A branch, with its leaves still green. It's longer than the door is wide.", "left167_sand" => "Sand, with shells in it. It's still a little wet at the bottom.", "left167_bones" => "Something lay down here. A deer, by the antlers.", "left167_jars" => "Two clay jars, empty, and the pieces of a third. A museum would want them.", "left167_idols" => "Seven little clay figures, in a ring. They're looking outwards.", "left167_candles" => "A ring of candle ends. None of them was let burn down.", "left167_bed" => "Somebody has slept here. The lamp is older than any country you could name.", "left167_tangle" => "A tangle of twine. One end's been cut. The other's been bitten.", _ => null
    };
}
