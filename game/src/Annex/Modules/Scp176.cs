using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-176 "Observable Time Loop" (Aelanna). User-approved card 2026-12-22: a room to look at, nothing to take or work out. The factory,
/// rebuilt on site: a rusty empty hall below; from the observation room over the entrance, through the one-way glass, the same hall white
/// and new, a machine, five people in white, four men in black armour, a flash, and again, every 11.3 seconds. In the hall itself there's
/// never anything. The order of things is the article's, to the tenth of a second.
/// Which of the two halls is there depends on whose eyes: each player's own machine shows one or the other.
/// </summary>
public sealed class Scp176 : AnnexModule
{
    public override string Number => "176";
    public override string Title => "Observable Time Loop";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 14f;
    public override float Depth => 15.6f;
    public override int EntranceKey => 3;   // the article gives none; Euclid default, Level 3

    const float H = 6.2f, Up = 3.1f, Zw = 4.53f, Xc = 4.6f, Beat = 11.3f, DoorZ = 10f; static readonly Vector3 C = new(-1.265f, 0, 10.13f);   // the hall's middle; north is back towards the entrance, east +x
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.2f, Up + 0.25f, 4.2f), new Vector3(-1.2f, 1.1f, 10.5f));
    public override float? PhotoFov => 68;
    Node3D _loop = null!, _real = null!, _leaf = null!; readonly Node3D[] _ring = new Node3D[3]; OmniLight3D _burst = null!; MeshInstance3D _core = null!; StandardMaterial3D _white = null!; readonly AnnexFigure[] _r = new AnnexFigure[5], _a = new AnnexFigure[4]; ShaderMaterial _spill = null!; OmniLight3D _under = null!; readonly OmniLight3D[] _muz = new OmniLight3D[3]; double _clock; bool _seen, _up; int _beat;

    public override void Build()
    {
        float hw = Width / 2; var rust = AnnexKit.Mat("metalpanels.jpg", new Color(0.5f, 0.39f, 0.31f)); var floor = AnnexKit.Mat("concretefloor.jpg", new Color(0.52f, 0.47f, 0.42f)); var con = AnnexKit.Mat("concretewall.jpg", new Color(0.62f, 0.58f, 0.53f)); Shell(floor, con, AnnexKit.Mat("concrete.jpg", new Color(0.5f, 0.46f, 0.42f)), H); Kit.Wall(new Vector3(-hw, Annex.CorrH, WallT), new Vector3(hw, Annex.CorrH, WallT), H - Annex.CorrH, con);   // (the front wall is thinner above the corridor: upstairs its ledge showed as a white line)
        // the wall under and round the observation room, its three windows; the hall's east wall with the employee entrance
        Partition(new Vector3(-hw, 0, Zw), new Vector3(hw, 0, Zw), H, con, new AnnexKit.Hole(0.7f, 3.3f, Up + 0.75f, Up + 2.35f, true), new AnnexKit.Hole(4.2f, 3.3f, Up + 0.75f, Up + 2.35f, true), new AnnexKit.Hole(7.7f, 2.3f, Up + 0.75f, Up + 2.35f, true), new AnnexKit.Hole(11.95f, 1.6f, 0, 2.3f));
        Partition(new Vector3(Xc, 0, Zw), new Vector3(Xc, 0, Depth), H, con, new AnnexKit.Hole(DoorZ - Zw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH)); Door(new Vector3(Xc, 0, DoorZ), 90);
        // the upper floor: over the lobby but for the stairwell, and over the corridor
        var slab = AnnexKit.Mat("metal3.jpg", new Color(0.55f, 0.5f, 0.46f)); void Deck(float x0, float x1, float z0, float z1) => Kit.Box(new Vector3((x0 + x1) / 2, Up - 0.1f, (z0 + z1) / 2), new Vector3(x1 - x0, 0.2f, z1 - z0), slab, 2f, true);
        const float S0 = -1.5f, S1 = -5.9f, Sz = 1.62f; float zf = WallT + 0.005f, zb = Zw - WallT / 2 - 0.005f; Deck(-hw + 0.005f, hw - 0.005f, Sz, zb); Deck(S0 + 0.1f, hw - 0.005f, zf, Sz - 0.002f); Deck(-hw + 0.005f, S1 - 0.002f, zf, Sz - 0.002f); Kit.Slab(Xc + WallT / 2, Zw + WallT / 2, hw, Depth, 2.95f, con, false);
        const int N = 16; float rise = Up / N, tr = (S0 - S1) / N; var step = AnnexKit.Mat("metal3.jpg", new Color(0.6f, 0.56f, 0.52f)); for (int i = 0; i < N; i++) Kit.Box(new Vector3(S0 - (i + 0.5f) * tr, (i + 1) * rise - 0.1f - (i == N - 1 ? 0.002f : 0), (zf + Sz) / 2 - 0.05f), new Vector3(tr, 0.2f, Sz - zf - 0.12f), step, 1f, true);
        var steel = AnnexMesh.Solid(new Color(0.42f, 0.27f, 0.17f), 0.85f); void Bar(Vector3 a, Vector3 b, float w) { var n = new Node3D { Position = (a + b) / 2 }; Root.AddChild(n); float l = a.DistanceTo(b); var d = (b - a) / l; n.Basis = new Basis(new Quaternion(Vector3.Right, d)); Kit.Box(Vector3.Zero, new Vector3(l, w, w), steel, 1f, false, n); }
        Bar(new Vector3(S0, 0.95f, Sz - 0.03f), new Vector3(S1, Up + 0.95f, Sz - 0.03f), 0.045f); for (int i = 0; i < 5; i++) { float u = (i + 0.4f) / 5; Bar(new Vector3(Mathf.Lerp(S0, S1, u), Up * u + 0.05f, Sz - 0.03f), new Vector3(Mathf.Lerp(S0, S1, u), Up * u + 0.95f, Sz - 0.03f), 0.035f); }
        // round the well: rails upstairs
        foreach (float y in new[] { 0.5f, 1.0f }) { Bar(new Vector3(S0 + 0.12f, Up + y, Sz + 0.03f), new Vector3(S1 + 0.05f, Up + y, Sz + 0.03f), 0.04f); Bar(new Vector3(S0 + 0.12f, Up + y, zf + 0.02f), new Vector3(S0 + 0.12f, Up + y, Sz + 0.03f), 0.04f); } for (int i = 0; i < 5; i++) Bar(new Vector3(Mathf.Lerp(S0 + 0.12f, S1 + 0.05f, i / 4f), Up + 0.002f, Sz + 0.03f), new Vector3(Mathf.Lerp(S0 + 0.12f, S1 + 0.05f, i / 4f), Up + 1f, Sz + 0.03f), 0.04f);
        Kit.Collider(new Vector3((S0 + S1) / 2 + 0.05f, Up + 0.6f, Sz + 0.03f), new Vector3(S0 - S1, 1.2f, 0.05f)); Kit.Collider(new Vector3(S0 + 0.12f, Up + 0.6f, 0.95f), new Vector3(0.05f, 1.2f, 1.4f)); Kit.Collider(new Vector3((S0 + S1) / 2, Up / 2 + 0.3f, Sz - 0.02f), new Vector3(S0 - S1, Up + 0.6f, 0.04f));
        Kit.Light(new Vector3(1.2f, 2.78f, 2.3f), new Color(1f, 0.88f, 0.7f), 4.6f, 9f); Kit.Light(new Vector3(5.8f, 2.8f, 9f), new Color(1f, 0.88f, 0.7f), 4.2f, 10f); Kit.Light(new Vector3(-3.6f, H - 0.12f, 2.6f), new Color(0.9f, 0.92f, 1f), 2.6f, 8f); Kit.Light(new Vector3(3.4f, H - 0.12f, 2.6f), new Color(0.9f, 0.92f, 1f), 2.6f, 8f);
        // upstairs: cameras at the glass, computers against the back wall, somebody's notes
        foreach (var (x, y) in new[] { (-4.9f, 8f), (-1.15f, 0f), (1.85f, -7f) }) Kit.Collider(new Vector3(x, Up + 0.6f, 3.62f), new Vector3(0.4f, 1.2f, 0.4f)); foreach (var (x, y) in new[] { (-4.9f, 188f), (-1.15f, 180f), (1.85f, 172f) }) Model("camera176", new Vector3(x, Up, 3.62f), y);
        Model("analysis176", new Vector3(2.7f, Up, WallT + 0.33f), 180); Kit.Collider(new Vector3(2.7f, Up + 0.6f, WallT + 0.33f), new Vector3(1.9f, 1.2f, 0.62f)); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(2.6f, Up, 1.5f), 4, 1f, true); Model("desk", new Vector3(hw - 0.55f, Up, 2.4f), 90, true); Turn(Doc("Document SCP-176", DocText, new Vector3(hw - 0.6f, Up + 0.79f, 2.65f)), -84); Turn(Doc("Addendum 176-1", Frames, new Vector3(hw - 0.62f, Up + 0.79f, 2.1f)), -97);
        WallMount(Kit.Plate("11.3 SECONDS\nIF ANYTHING IN IT IS EVER DIFFERENT,\nWAKE SOMEBODY.", new Vector3(5.4f, Up + 1.6f, Zw - WallT / 2 - 0.014f), 180, 1.1f, AnnexPlates.Style.Caution), "176 beat"); WallMount(Kit.Plate("OBSERVATION ROOM\nUP THE STAIRS", new Vector3(-0.55f + 2.2f, 1.75f, Zw - WallT / 2 - 0.014f), 180, 0.7f, AnnexPlates.Style.White), "176 up"); WallMount(Kit.Plate("FACTORY FLOOR", new Vector3(3.9f, 1.75f, Zw - WallT / 2 - 0.014f), 180, 0.6f, AnnexPlates.Style.White), "176 floor");
        // the inner door, from this side only: whatever's behind it, it isn't the hall that you can walk into
        var dk = AnnexMesh.Solid(new Color(0.25f, 0.2f, 0.17f), 0.8f); const float Dx = 3.85f; float zd = Zw - WallT / 2;   // (0.4 m of wall between it and the last window: they touched, user 2026-12-28)
        Kit.Box(new Vector3(Dx, Up + 1.015f, zd - 0.022f), new Vector3(0.82f, 1.97f, 0.036f), dk, 1f, false); foreach (int k in new[] { -1, 1 }) Kit.Box(new Vector3(Dx + k * 0.45f, Up + 1.03f, zd - 0.03f), new Vector3(0.07f, 2.06f, 0.06f), steel, 1f, false); Kit.Box(new Vector3(Dx, Up + 2.04f, zd - 0.03f), new Vector3(0.83f, 0.07f, 0.06f), steel, 1f, false); foreach (float y in new[] { 0.55f, 1.45f }) Kit.Box(new Vector3(Dx, Up + y, zd - 0.043f), new Vector3(0.6f, 0.62f, 0.008f), AnnexMesh.Solid(new Color(0.2f, 0.16f, 0.135f), 0.85f), 1f, false); Kit.Box(new Vector3(Dx - 0.33f, Up + 1.0f, zd - 0.055f), new Vector3(0.05f, 0.12f, 0.03f), steel, 1f, false);
        // the light under it, and on the floor in front (not a lamp in there: a lamp here, low down, so nothing of the hall downstairs changes)
        Kit.Box(new Vector3(Dx, Up + 0.0155f, zd - 0.02f), new Vector3(0.82f, 0.027f, 0.02f), new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.96f, 0.98f, 1f) }, 1f, false);
        _spill = new ShaderMaterial { Shader = new Shader { Code = "shader_type spatial; render_mode unshaded, blend_add, shadows_disabled; uniform float k=1.0; void fragment(){ float d=UV.y; float x=abs(UV.x-0.5)*2.0; float w=0.62+0.38*d; ALBEDO=vec3(0.86,0.93,1.0)*k*0.5*pow(1.0-d,2.6)*smoothstep(w,w-0.3,x); }" } }; Root.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.3f, 0.85f) }, MaterialOverride = _spill, Position = new Vector3(Dx, Up + 0.006f, zd - 0.03f - 0.425f), RotationDegrees = new Vector3(-90, 180, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _under = new OmniLight3D { Position = new Vector3(Dx, Up + 0.07f, zd - 0.16f), LightColor = new Color(0.86f, 0.93f, 1f), LightEnergy = 0.5f, OmniRange = 1.3f, OmniAttenuation = 1.4f }; Root.AddChild(_under); _under.SetMeta(AnnexRoomSync.OwnAnim, true);
        ClickBox(new Vector3(Dx, Up + 1.0f, zd - 0.03f), new Vector3(0.42f, 1f, 0.05f), 2f, () => Say("It gives as much as a wall would. There's white light under it.", 5)); ClickBox(new Vector3(-1.2f, Up + 1.55f, Zw - WallT / 2), new Vector3(5f, 0.8f, 0.05f), 1.6f, () => Say("The glass is warm. You can't hear them. You can't make them hear you.", 5));
        Hall(rust); Loop176(); Swap(false);
    }
    /// <summary>The hall as it is.</summary>
    void Hall(Material rust)
    {
        _real = new Node3D(); _real.SetMeta(AnnexRoomSync.OwnAnim, true); Root.AddChild(_real); var s = AnnexModels.Make("scrap176")!; _real.AddChild(s); s.Position = C; foreach (float z in new[] { 7.4f, 12.8f }) { var l = Kit.Light(new Vector3(C.X, H - 0.12f, z), new Color(1f, 0.8f, 0.58f), 5.5f, 13f); l.Reparent(_real); }
        // from down here the glass is a mirror gone dark
        var m = new StandardMaterial3D { AlbedoColor = new Color(0.035f, 0.04f, 0.045f), Roughness = 0.25f, Metallic = 0.3f }; foreach (var (x, w) in new[] { (-4.65f, 3.36f), (-1.15f, 3.36f), (1.85f, 2.36f) }) { var q = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(w, 1.66f) }, MaterialOverride = m, Position = new Vector3(x, Up + 1.55f, Zw + WallT / 2 + 0.006f) }; _real.AddChild(q); }
        // the stub of the stairs that used to go up
        for (int i = 0; i < 3; i++) Kit.Box(new Vector3(3.55f - i * 0.02f, Up - 0.12f - i * 0.02f, Zw + WallT / 2 + 0.16f + i * 0.02f), new Vector3(0.07f, 0.06f, 0.3f), rust, 1f, false, _real);
    }

    // ---------------------------------------------------------------- the 11.3 seconds

    MeshInstance3D Face(Vector3 at, Vector2 size, Vector3 rot, Material m) { var q = new MeshInstance3D { Mesh = new QuadMesh { Size = size }, MaterialOverride = m, Position = at, RotationDegrees = rot, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; _loop.AddChild(q); return q; }
    void Loop176()
    {
        _loop = new Node3D(); _loop.SetMeta(AnnexRoomSync.OwnAnim, true); Root.AddChild(_loop); var wall = AnnexKit.Mat("whitewall.jpg", new Color(1f, 1f, 1f)); wall = (StandardMaterial3D)wall.Duplicate(); wall.Uv1Scale = new Vector3(5, 3, 1); var fl = AnnexMesh.Solid(new Color(0.78f, 0.8f, 0.81f), 0.6f); var dark = AnnexMesh.Solid(new Color(0.02f, 0.02f, 0.025f), 1);
        // clean faces a little inside the real ones
        float x0 = -7 + 0.045f, x1 = Xc - WallT / 2 - 0.03f, z0 = Zw + WallT / 2 + 0.03f, z1 = Depth - 0.045f, cx = (x0 + x1) / 2, cz = (z0 + z1) / 2; Face(new Vector3(cx, 0.09f, cz), new Vector2(x1 - x0, z1 - z0), new Vector3(-90, 0, 0), fl); Face(new Vector3(cx, H - 0.24f, cz), new Vector2(x1 - x0, z1 - z0), new Vector3(90, 0, 0), wall); Face(new Vector3(x0, H / 2, cz), new Vector2(z1 - z0, H), new Vector3(0, 90, 0), wall); Face(new Vector3(cx, H / 2, z1), new Vector2(x1 - x0, H), new Vector3(0, 180, 0), wall);
        const float dw = 1.3f, dh = 2.3f; Face(new Vector3(x1, H / 2, (z0 + DoorZ - dw / 2) / 2), new Vector2(DoorZ - dw / 2 - z0, H), new Vector3(0, -90, 0), wall); Face(new Vector3(x1, H / 2, (z1 + DoorZ + dw / 2) / 2), new Vector2(z1 - DoorZ - dw / 2, H), new Vector3(0, -90, 0), wall); Face(new Vector3(x1, (H + dh) / 2, DoorZ), new Vector2(dw, H - dh), new Vector3(0, -90, 0), wall); Face(new Vector3(x1 + 0.012f, dh / 2, DoorZ), new Vector2(dw, dh), new Vector3(0, -90, 0), dark);
        _leaf = new Node3D { Position = new Vector3(x1 - 0.025f, 0.09f, DoorZ + dw / 2) }; _loop.AddChild(_leaf); Kit.Box(new Vector3(0, dh / 2 - 0.05f, -dw / 2), new Vector3(0.04f, dh - 0.1f, dw - 0.02f), AnnexMesh.Solid(new Color(0.7f, 0.73f, 0.75f), 0.6f), 1f, false, _leaf); Kit.Box(new Vector3(-0.045f, 1.05f, -dw + 0.15f), new Vector3(0.05f, 0.05f, 0.16f), AnnexMesh.Solid(new Color(0.3f, 0.31f, 0.33f), 0.5f), 1f, false, _leaf);
        foreach (var (x, z) in new[] { (-3.2f, 2.9f), (3.2f, 2.9f), (-3.2f, -2.9f), (3.2f, -2.9f) }) { var l = Kit.Light(new Vector3(C.X + x, H - 0.26f, C.Z + z), new Color(0.93f, 0.97f, 1f), 1.1f, 8f, false, false); l.Reparent(_loop); Face(new Vector3(C.X + x, H - 0.25f, C.Z + z), new Vector2(2.2f, 0.35f), new Vector3(90, 0, 0), new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.95f, 0.98f, 1f) }); }
        Node3D M(string n, Vector3 at, float yaw) { var m = AnnexModels.Make(n)!; _loop.AddChild(m); m.Position = C + at + Vector3.Up * 0.09f; m.RotationDegrees = new Vector3(0, yaw, 0); return m; }
        var mach = M("machine176", default, 0); for (int i = 0; i < 3; i++) _ring[i] = (Node3D)mach.FindChild("Ring" + i, true, false); _core = (MeshInstance3D)mach.FindChild("Core", true, false); _core.MaterialOverride = (Material)_core.MaterialOverride.Duplicate(); _burst = new OmniLight3D { Position = C + Vector3.Up * 1.5f, LightColor = new Color(0.8f, 0.92f, 1f), OmniRange = 16, LightEnergy = 0, OmniAttenuation = 0.7f }; _loop.AddChild(_burst);
        M("standing176", new Vector3(5.25f, 0, 4.95f), 25); M("desk176", new Vector3(-4.7f, 0, 4.55f), 0); for (int i = 0; i < 5; i++) { _r[i] = i == 2 ? AnnexFigure.Make("GFX\\npcs\\clerk.b3d", 210, null, AnnexMesh.AssetPath("npc/suit176_f.jpg")) : AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210, null, AnnexMesh.AssetPath($"npc/suit176_{i}.jpg")); _loop.AddChild(_r[i]); } for (int i = 0; i < 4; i++) { _a[i] = AnnexFigure.Make("GFX\\npcs\\guard.b3d", 100, new Color(0.13f, 0.13f, 0.14f)); _loop.AddChild(_a[i]); } for (int i = 0; i < 3; i++) { _muz[i] = new OmniLight3D { LightColor = new Color(1f, 0.8f, 0.45f), OmniRange = 4.5f, LightEnergy = 0 }; _loop.AddChild(_muz[i]); }
        _white = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(1, 1, 1, 0) }; Face(new Vector3(cx, Up + 1.55f, z0 - 0.012f), new Vector2(x1 - x0, 1.9f), new Vector3(0, 180, 0), _white);
    }
    // the script (Addendum 176-1), about the hall's middle: #1 south-east at the standing monitor, #2 beside him with a clipboard, #3 south-west at the desk, #4 in front to the north-east with his back to the glass, #5 north-west
    // (rebuilt 2026-12-28, user: "the npcs in the loop walk thru the equipment", "the npc corpses clip thru the wall": everybody keeps to the 2 m of
    //  floor between the machine's plinth, +-3.7 by +-3.3, and the walls, +-5.7 by +-5.4, and "lies" is the way they fall, along it. Test arg "walk" measures it.)
    static readonly (Vector3 at, float yaw, float falls, float lies)[] Staff = { (new(4.62f, 0, 3.95f), 225, 8.1f, 180), (new(2.7f, 0, 4.34f), 60, 8.0f, -90), (new(-4.7f, 0, 3.75f), 180, -1, 0), (new(2.1f, 0, -4.36f), 180, 7.2f, -90), (new(-4.61f, 0, -2.0f), -90, 7.8f, 180) };
    static readonly (float t, Vector3 at)[][] Men =
    {
        new[] { (5.9f, new Vector3(5.45f, 0, -0.1f)), (6.7f, new Vector3(4.75f, 0, -1.6f)), (7.9f, new Vector3(4.65f, 0, -2.4f)), (9.4f, new Vector3(4.3f, 0, -3.1f)), (11.3f, new Vector3(4.28f, 0, -3.12f)) }, new[] { (6.3f, new Vector3(5.45f, 0, -0.1f)), (7.2f, new Vector3(4.85f, 0, 0.9f)), (8.4f, new Vector3(4.75f, 0, 1.4f)), (10.4f, new Vector3(4.7f, 0, 1.75f)), (11.3f, new Vector3(4.7f, 0, 1.8f)) },
        new[] { (6.7f, new Vector3(5.45f, 0, -0.1f)), (7.0f, new Vector3(5.1f, 0, -0.4f)), (7.6f, new Vector3(5.2f, 0, -1.9f)), (9.2f, new Vector3(5.1f, 0, -4.6f)), (10.4f, new Vector3(3.2f, 0, -4.7f)), (11.3f, new Vector3(3.1f, 0, -4.7f)) }, new[] { (7.1f, new Vector3(5.45f, 0, -0.1f)), (7.7f, new Vector3(5.1f, 0, -0.2f)), (11.3f, new Vector3(5.1f, 0, -0.2f)) },
    };
    static readonly (int man, float from, float to, int at)[] Fire = { (0, 7.05f, 7.3f, 3), (0, 7.6f, 7.9f, 4), (1, 7.85f, 8.05f, 1), (1, 8.05f, 8.35f, 0) };
    void Pose(float t)
    {
        for (int i = 0; i < 5; i++)
        {
            var (at, yaw, falls, lies) = Staff[i]; float tilt = 0; var f = _r[i]; float y = 0.09f, fr = 210 + (t * 7 + i * 6) % 25; if (falls > 0 && t > falls) { fr = Mathf.Min(19, 1 + (t - falls) * 20); yaw += Mathf.Wrap(lies - yaw, -180, 180) * Mathf.SmoothStep(0, 1, Mathf.Min(1, (t - falls) * 2.4f)); }
            else if (i == 2 && t > 7.3f) { float k = Mathf.SmoothStep(0, 1, Mathf.Clamp((t - 7.3f) / 0.9f, 0, 1)), c = Mathf.SmoothStep(0, 1, Mathf.Clamp((t - 8.3f) / 1.7f, 0, 1)); tilt = -84 * k; at.Z += -1.35f * k + 0.55f * c; y += 0.17f * k; yaw += 5 * Mathf.Sin(t * 9) * (c is > 0 and < 1 ? 1 : 0); fr = 210; }   // (back from it, down flat, and in under the desk)
            else if (t > 6 && i is 0 or 1) yaw = Mathf.Lerp(yaw, i == 0 ? 165 : -50, Mathf.Clamp((t - 6.3f) * 1.6f, 0, 1)); f.Position = C + at + Vector3.Up * y; f.RotationDegrees = new Vector3(tilt, yaw, 0); f.SetFrame(fr); if (tilt < -60) f.Reach(f.Sk!.GlobalBasis.Inverse() * (Root.GlobalBasis * Vector3.Back), 0.8f, 0.25f);
        }
        foreach (var m in _muz) m.LightEnergy = 0;
        for (int i = 0; i < 4; i++)
        {
            var p = Men[i]; var f = _a[i]; f.Visible = t >= p[0].t; if (!f.Visible) continue; int k = 0; while (k < p.Length - 2 && t > p[k + 1].t) k++; float u = Mathf.Clamp((t - p[k].t) / (p[k + 1].t - p[k].t), 0, 1); var at = p[k].at.Lerp(p[k + 1].at, u); var d = p[k + 1].at - p[k].at; float sp = d.Length() / (p[k + 1].t - p[k].t); float yaw = d.Length() > 0.1f ? YawToward(p[k].at, p[k + 1].at) : 90, fr = sp > 0.15f ? 1 + (t * Mathf.Clamp(sp, 0.8f, 2.2f) * 26) % 37 : 302 + (t * 12) % 42;
            foreach (var (man, a, b, who) in Fire) if (man == i && t > a - 0.45f && t < b + 0.15f) { yaw = YawToward(at, Staff[who].at); fr = 302; if (t > a && t < b) { fr = 245 + t * 24 % 3; if ((int)(t * 22) % 2 == 0) { var dir = (Staff[who].at - at).Normalized(); _muz[i].Position = C + at + dir * 0.75f + Vector3.Up * 1.45f; _muz[i].LightEnergy = 3; } } } if (i == 3 && t > 7.7f) yaw = 90 + 35 * Mathf.Sin(t * 1.4f); f.Position = C + at + Vector3.Up * 0.09f; f.RotationDegrees = new Vector3(0, yaw, 0); f.SetFrame(fr);
        }
        float o = t < 5.9f ? 0 : Mathf.Min(1, (t - 5.9f) * 6); _leaf.Rotation = new Vector3(0, -1.75f * o + 0.05f * Mathf.Sin((t - 6) * 18) * Mathf.Max(0, 1 - (t - 6) * 2) * o, 0);
        float g = t / Beat; for (int i = 0; i < 3; i++) _ring[i].Rotation = new Vector3(i == 1 ? t * (1 + g) : 0, t * (0.8f + i * 0.4f) * (1 + g * 2), i == 2 ? t * 0.7f : 0); ((StandardMaterial3D)_core.MaterialOverride).EmissionEnergyMultiplier = 1.2f + 5 * g * g; float fl = Mathf.Max(Mathf.Clamp((t - (Beat - 0.22f)) / 0.22f, 0, 1), _beat > 0 ? Mathf.Clamp(1 - t / 0.45f, 0, 1) : 0); _burst.LightEnergy = 1 + 1.5f * g + fl * 14; _white.AlbedoColor = new Color(1, 1, 1, fl * fl); _under.LightEnergy = 0.5f + 1.6f * fl; _spill.SetShaderParameter(Sn.Of("k"), 1 + 1.6f * fl);
    }
    void Swap(bool up) { _up = up; _loop.Visible = up; _real.Visible = !up; }
    /// <summary>Each machine for its own eyes; nothing about it is shared, and nothing about it changes.</summary>
    void See(float dt)
    {
        _clock += dt; float t = (float)(_clock % Beat); int b = (int)(_clock / Beat); if (b != _beat) { _beat = b; if (_up && Players.Local is { } me) Sfx.Play2D(me, AnnexMesh.AssetPath("flash176.wav"), 0.55f); }
        if (Annex.PhotoMode) { if (!_up) Swap(true); Pose(2.5f); return; } if (Root.GetViewport()?.GetCamera3D() is not { } c || !c.IsInsideTree()) return; var l = L(c.GlobalPosition); bool up = InsideLocal(l, 0.5f) && l.Y > Up - 0.2f && l.Z < Zw + 0.05f; if (up != _up) Swap(up); if (!up) { _shot = 0; return; } Pose(t);
        int n = Fire.Count(f => t > f.from); if (n > _shot && Players.Local is { } p) Sfx.Play2D(p, AnnexMesh.AssetPath("shots176.wav"), 0.35f); _shot = n;
    }
    int _shot;
    static readonly bool Log = Array.IndexOf(CmdArgs.All, "--annexlog") >= 0; float _say;
    public override void JoinerTick(float dt) { See(dt); if (Log && (_say -= dt) < 0) { _say = 4; GD.Print($"[176] joiner's eyes: up {_up} loop {_loop.Visible} hall {_real.Visible} at {(Players.Local is { } p ? L(p.GlobalPosition) : default):0.0}"); } }
    public override void Tick(float ft) => See(ft / 70f);
    float _long;
    public override string[] PerPlayer => new[] { "_seen", "_long" };
    public override void PlayerTick(float ft)
    {
        var l = PlayerLocal; if (!(InsideLocal(l) && l.Y > Up && l.Z < Zw)) return; _long += ft / 70f; if (!_seen && _long > 1) { _seen = true; Say("Through the glass the hall is white, and lit, and full of people. None of them looks up.", 7); } if (_long - ft / 70f < 25 && _long >= 25) Say("Again. The one at the desk reaches for something, and never gets to it.", 6);
    }
    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("176")] = Live.Of(_seen);
    public override void LoadLive(Dictionary<string, string> from) { if (Live.In(from, "176", 1, out var s)) _seen = s.B(0); }
    public override string Describe() => $"t {_clock % Beat:0.0} beat {_beat} up {_up} loop {_loop.Visible} real {_real.Visible} me {PlayerLocal:0.0} | {Messages.Text}";
    int _tst; public override int StepTest => 16;
    /// <summary>Everybody's bones through the whole of it: how far into the walls, the plinth or the furniture (m).</summary>
    void Walk176()
    {
        var bad = new Dictionary<string, (float d, float t, Vector3 at)>(); for (float t = 0; t < Beat; t += 0.05f)
        {
            Pose(t); for (int i = 0; i < 9; i++) { var f = i < 5 ? _r[i] : _a[i - 5]; if (!f.Visible || f.Sk == null) continue; for (int b = 0; b < f.Sk.GetBoneCount(); b++) { var p = L(f.Sk.GlobalTransform * f.Sk.GetBoneGlobalPose(b).Origin) - C; if (p.Y < -0.5f || p.Y > 2.2f) continue; void In(string what, float d) { if (d <= 0.001f) return; string k = (i < 5 ? $"staff {i + 1}" : $"man {i - 4}") + " " + what; if (!bad.TryGetValue(k, out var o) || o.d < d) bad[k] = (d, t, p); }
                if (!(p.X > 5 && Mathf.Abs(p.Z + 0.13f) < 0.65f)) In("wall", Mathf.Max(Mathf.Abs(p.X) - 5.62f, Mathf.Abs(p.Z) - 5.34f)); In("machine", p.Y > 0.17f && (Mathf.Abs(p.X) > 3.6f || Mathf.Abs(p.Z) > 3.2f) ? 0 : Mathf.Min(3.75f - Mathf.Abs(p.X), 3.35f - Mathf.Abs(p.Z)));   // (a hand can lie on the plinth's edge, 0.12 high)
                 In("floor", 0.04f - p.Y); if (i != 2) In("desk", Mathf.Min(0.8f - Mathf.Abs(p.X + 4.7f), 0.42f - Mathf.Abs(p.Z - 4.55f))); else In("desk top", Mathf.Min(Mathf.Min(0.75f - Mathf.Abs(p.X + 4.7f), 0.38f - Mathf.Abs(p.Z - 4.55f)), 0.08f - Mathf.Abs(p.Y - 0.83f))); In("monitor", 0.26f - new Vector2(p.X - 5.25f, p.Z - 4.95f).Length()); } }
            for (int i = 0; i < 4; i++) for (int j = 0; j < 5; j++) if (_a[i].Visible && Staff[j].falls > 0 && t > Staff[j].falls + 1 && _r[j].Sk is { } sk) for (int b = 0; b < sk.GetBoneCount(); b++) { var d = sk.GlobalTransform * sk.GetBoneGlobalPose(b).Origin - _a[i].GlobalPosition; d.Y = 0; if (d.Length() < 0.2f) bad[$"man {i + 1} steps on {j + 1}"] = (0.2f - d.Length(), t, default); }
        }
        GD.Print("[cross] 176 walk: " + (bad.Count == 0 ? "clear" : string.Join(" | ", bad.OrderByDescending(b => b.Value.d).Select(b => $"{b.Key} {b.Value.d:0.00} at {b.Value.t:0.0} {b.Value.at:0.0}"))));
        for (int j = 0; j < 5; j++) { Pose(Beat - 0.3f); GD.Print($"[cross] 176 walk: staff {j + 1} feet {L(_r[j].GlobalPosition) - C:0.0} head {L(_r[j].BoneWorld("head")) - C:0.0}"); }
    }
    public override void Test(string arg) { _tst++; if (arg is "two" or "swap")   // co-op ("swap": the other way about): the host up at the glass, the joiner downstairs by the door, in the hall, on the stairs, outside
        {
            var host = Players.All.OrderBy(p => p.Slot).First(); var other = Players.All.OrderBy(p => p.Slot).Last(); var up = new Vector3(-1.1f, Up + 0.75f, 2.9f); var at = new[] { new Vector3(1.0f, 0.7f, 1.2f), new Vector3(4.0f, 0.7f, 6.5f), new Vector3(-2.6f, 1.5f, 1f), new Vector3(0, 0.7f, -1.2f) }; int i = (_tst - 1) / 3 % 4; bool flip = arg == "swap";
            if (_tst % 3 == 1) { (flip ? other : host).Teleport(W(up), Mathf.DegToRad(RootYawDeg + 180)); (flip ? host : other).Teleport(W(at[i]), Mathf.DegToRad(RootYawDeg + 180)); } if (_tst % 3 == 0) GD.Print($"[cross] 176 two {(flip ? "joiner" : "host")} at the glass, the other at {at[i]:0.0}: host's eyes up {_up} loop {_loop.Visible} hall {_real.Visible} | host {L(host.GlobalPosition):0.0} joiner {L(other.GlobalPosition):0.0}"); return;
        }
        if (arg == "walk") { if (_tst == 2) Walk176(); return; } if (_tst == 1) Player.Teleport(W(arg == "hall" ? new Vector3(-1, 0.7f, 6) : new Vector3(-1.1f, Up + 0.75f, 2.9f)), Mathf.DegToRad(RootYawDeg + 180)); if (_tst % 4 == 0) GD.Print($"[cross] 176 {arg}: {Describe()}"); }

    const string DocText = "Item #: SCP-176\nObject Class: Euclid\n\nSpecial Containment Procedures: High-speed cameras in the observation room record SCP-176 without a break, and the analysis computers compare each run with the one before. **If anything in it is ever different, save everything and wake the senior staff.**\n\nDescription: SCP-176 is a disused chemical factory: one hall, and an observation room above it, behind one-way glass. It was moved here in pieces and put up again.\n\nThe hall is empty. There is rust, and some scrap.\n\nFrom the observation room, the windows show the same hall white and clean, with a large machine in the middle and five people in white working at it. At 5.9 seconds four armed men come in. At 11.3 seconds the machine gives off a flash, and it all begins again. **It has never varied.**\n\nThe door and windows between the two cannot be got through. What is put through them is cut off clean, and has never been found.\n\n— original article: Aelanna (CC BY-SA 3.0)";
    const string Frames = "ADDENDUM 176-1: WHO IS WHO\n(seen from the glass; north is this side)\n\n#1   South-east, reading a standing monitor. 8.1 s.\n#2   Beside #1, clipboard. 8.0 s. Falls behind the machine.\n#3   South-west, at the desk. They don't see her at first. She goes under it, and reaches for something.\n#4   In front of the machine, his back to us. 7.2 s.\n#5   North-west. Hardly in view. 7.8 s, we think.\n\nMan 1   In first. #4, #5, then goes to the machine.\nMan 2   Turns left. #2, #1.\nMan 3   Turns right, and comes in under this window.\nMan 4   Stays at the door.\n\nThere are no marks on them. We don't know who any of the nine are. We don't know if it has happened yet.";
}
