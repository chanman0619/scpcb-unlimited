using ScpcbD.Player;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-860-2, the forest monster (Case NPCtype860). 0 hidden; 1 glimpsed among the trees off the
/// path (waits until seen, then turns away or stalks you, gone past 15 units); 2 appears on the
/// path next to yours and follows the paths toward you, giving chase when seen within 8 units or
/// when you keep running; 3 charges and kills. Its eyes glow through the fog past 8 units.
/// </summary>
public partial class Npc860 : NpcBasic
{
    public ForestBuilder? Forest;
    public Sim.Map.Forest? Grid;
    Sprite3D _eyes = null!;

    public override void _Ready()
    {
        LoadModel("GFX\\npcs\\forestmonster.b3d", 0.5f / 20f, 0.25f);
        Speed = 8.0f / 100f;
        ObjPitch = -90; ObjYOffset = -0.1f;
        // EntityFX 1
        void Visit(Node n)
        {
            if (n is MeshInstance3D mi && mi.Mesh != null)
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                    if ((mi.GetActiveMaterial(s)?.Duplicate() as StandardMaterial3D) is { } m) { m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded; mi.SetSurfaceOverrideMaterial(s, m); }
            foreach (var c in n.GetChildren()) Visit(c);
        }
        Visit(Obj);
        _eyes = new Sprite3D
        {
            Texture = TextureCache.Load(GamePaths.Resolve("GFX\\npcs\\860_eyes.png")),
            Shaded = false, NoDepthTest = false, Billboard = BaseMaterial3D.BillboardModeEnum.Disabled,
            AlphaCut = SpriteBase3D.AlphaCutMode.Disabled, Visible = false,
        };
        _eyes.PixelSize = 0.2f * K / Mathf.Max(_eyes.Texture?.GetWidth() ?? 1, 1);
        _eyes.MaterialOverride = new StandardMaterial3D
        {
            AlbedoTexture = _eyes.Texture, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            NoDepthTest = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        GetParent().CallDeferred(Node.MethodName.AddChild, _eyes);
        Hide860();
    }

    public override void _ExitTree() { if (IsInstanceValid(_eyes)) _eyes.QueueFree(); }

    void Hide860() { Obj.Visible = false; PlaceAt(new Vector3(0, -110, 0)); }
    bool InViewSelf => InView(B + new Vector3(0, 0.5f, 0));
    void Step2(float range, float vol = 1) => Sfx.Play3D(this, $"SFX\\Step\\StepForest{Rand(1, 3)}.ogg", range, vol);
    void Cancer(int a, int b, float range = 10) => Sfx.Play3D(this, $"SFX\\SCP\\860\\Cancer{Rand(a, b)}.ogg", range);

    /// <summary>Find860Angle: toward the neighbouring path tile that's closer to the player's tile.</summary>
    float FindAngle()
    {
        var fb = Forest!; var g = Grid!;
        var (pxf, pzf) = fb.TileOf(PB);
        int px = Mathf.FloorToInt(pxf), pz = Mathf.FloorToInt(pzf);
        var (xf, zf) = fb.TileOf(B);
        int xt = Mathf.FloorToInt(xf), zt = Mathf.FloorToInt(zf);
        const int gs = Sim.Map.Forest.GridSize;
        if (xt != px || zt != pz)
        {
            for (int x2 = Mathf.Max(xt - 1, 0); x2 <= Mathf.Min(xt + 1, gs - 1); x2++)
                for (int z2 = Mathf.Max(zt - 1, 0); z2 <= Mathf.Min(zt + 1, gs - 1); z2++)
                    if (g.Grid[z2 * gs + x2] > 0 && (x2 != xt || z2 != zt) && (x2 == xt || z2 == zt)
                        && Mathf.Abs(px - x2) + Mathf.Abs(pz - z2) < Mathf.Abs(px - xt) + Mathf.Abs(pz - zt))
                        return YawTo(B, fb.TileCentre(x2, z2, B.Y));
            return Yaw;
        }
        return YawTo(B, PB);
    }

    protected override void Tick()
    {
        if (Facility.PlayerRoom?.Template.Name != "room860" || Forest == null || Grid == null) return;
        var fb = Forest; var g = Grid;
        const int gs = Sim.Map.Forest.GridSize;
        float dist = B.DistanceTo(PB);
        float prev = Frame;
        switch ((int)State)
        {
            case 0:
                Obj.Visible = false; State2 = 0;
                PlaceAt(new Vector3(0, -100, 0));
                break;
            case 1:
                if (B.Y <= -100)
                {
                    // somewhere among the trees next to the player's tile, out of sight
                    var (xf, zf) = fb.TileOf(PB);
                    int x = Mathf.FloorToInt(xf), z = Mathf.FloorToInt(zf);
                    bool placed = false;
                    for (int x2 = Mathf.Max(x - 1, 1); x2 <= Mathf.Min(x + 1, gs) && !placed; x2 += 2)
                        for (int z2 = Mathf.Max(z - 1, 1); z2 <= Mathf.Min(z + 1, gs); z2 += 2)
                        {
                            if (g.Grid[z2 * gs + x2] != 0) continue;
                            var at = fb.TileCentre((x2 + x) / 2f, (z2 + z) / 2f, fb.PivotB.Y + 2.3f);
                            if (InView(at)) PlaceAt(new Vector3(0, -110, 0));
                            else { PlaceAt(at); placed = true; break; }
                        }
                    if (placed)
                    {
                        Step2(15, 0.5f);
                        Yaw = YawTo(B, PB);
                        switch (Rand(1, 3))
                        {
                            case 1: SetFrame(2); break;
                            case 2: SetFrame(201); break;
                            default: Yaw += 90; SetFrame(299); break;
                        }
                        State2 = 0;
                    }
                }
                else
                {
                    Obj.Visible = true;
                    if (State2 == 0)
                    {
                        // it doesn't move until you've seen it
                        if (InViewSelf) { State2 = 1; if (Rand(1, 8) == 1) Cancer(0, 2, 20); }
                    }
                    else if (Frame <= 199)
                    {
                        Animate(2, 199, 0.5f, false);
                        if (Frame >= 199) { SetFrame(298); Step2(15); }
                    }
                    else if (Frame <= 297)
                    {
                        Yaw = YawTo(B, PB);
                        Animate(200, 297, 0.5f, false);
                        if (Frame >= 297) { SetFrame(298); Step2(15); }
                    }
                    else
                    {
                        // point_direction runs player -> monster: it turns and walks off into the trees
                        Yaw = CurveAngle(YawTo(PB, B), Yaw, 20);
                        Animate(298, 316, CurrSpeed * 10);
                        CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 10);
                        MoveForward(CurrSpeed);
                        if (dist > 15) { Hide860(); State = 0; State2 = 0; }
                    }
                }
                break;
            case 2:
                Obj.Visible = true;
                if (B.Y <= -100)
                {
                    // on the path next to the player's tile
                    var (xf, zf) = fb.TileOf(PB);
                    int x = Mathf.FloorToInt(xf), z = Mathf.FloorToInt(zf);
                    bool done = false;
                    for (int x2 = Mathf.Max(x - 1, 1); x2 <= Mathf.Min(x + 1, gs) && !done; x2++)
                        for (int z2 = Mathf.Max(z - 1, 1); z2 <= Mathf.Min(z + 1, gs); z2++)
                        {
                            if (!(g.Grid[z2 * gs + x2] > 0 && (x2 != x || z2 != z) && (x2 == x || z2 == z))) continue;
                            PlaceAt(fb.TileCentre(x2, z2, fb.PivotB.Y + 1.0f));
                            if (InViewSelf) Player.BlinkTimer = -10;
                            else { done = true; break; }
                        }
                }
                else
                {
                    Yaw = CurveAngle(FindAngle(), Yaw, 80);
                    CurrSpeed = Units.CurveValue(Speed * 0.3f, CurrSpeed, 50);
                    MoveForward(CurrSpeed);
                    Animate(494, 569, CurrSpeed * 25);
                    if (State2 == 0 && dist < 8 && InViewSelf)
                    {
                        Sfx.Play2D(this, $"SFX\\SCP\\860\\Chase{Rand(1, 2)}.ogg");
                        Cancer(0, 2);
                        State2 = 1;
                    }
                    if (Player.CurrSpeed > 0.03f)
                    {
                        // running gives you away
                        State3 += 1;
                        if (Rnd(0, 5000) < State3) Cancer(0, 2);
                    }
                    else State3 = Mathf.Max(State3 - 1, 0);
                    if (dist < 4.5f || State3 > Rnd(200, 250)) { Cancer(3, 5); State = 3; }
                    if (dist > 20) { State = 0; State2 = 0; Hide860(); }
                }
                if ((prev < 533 && Frame >= 533) || (prev > 568 && Frame < 2)) Step2(15, 0.6f);
                break;
            case 3:
                Obj.Visible = true;
                Yaw = CurveAngle(FindAngle(), Yaw, 40);
                if (dist < 1.1f || (Frame > 451 && Frame < 493) || Player.KillTimer < 0)
                {
                    Player.DeathMsg = "";
                    CurrSpeed = Units.CurveValue(0, CurrSpeed, 5);
                    Animate(451, 493, 0.5f, false);
                    if (prev < 461 && Frame >= 461) { if (Player.KillTimer >= 0) Player.KillAs(DeathKind.Lift, GlobalPosition, ""); Sfx.Play2D(this, "SFX\\General\\Slash1.ogg"); }
                    if (prev < 476 && Frame >= 476) Sfx.Play2D(this, "SFX\\General\\Slash2.ogg");
                    if (prev < 486 && Frame >= 486) Sfx.Play2D(this, "SFX\\General\\Slash2.ogg");
                }
                else
                {
                    CurrSpeed = Units.CurveValue(Speed * 0.8f, CurrSpeed, 10);
                    Animate(298, 316, CurrSpeed * 10);
                    if (prev < 307 && Frame >= 307) Step2(10);
                }
                MoveForward(CurrSpeed);
                break;
        }
        // the eyes glowing through the fog
        if (State != 0 && dist > 8)
        {
            _eyes.Visible = true;
            _eyes.Modulate = new Color(1, 1, 1, Mathf.Min(dist - 8, 1));
            float ya = Mathf.DegToRad(Yaw - 180);
            var head = B + new Vector3(0, -0.1f, 0);
            // MoveEntity(0, 30*0.025, -33*0.025) along the turned-around yaw
            var e = head + new Vector3(0, 30 * 0.025f, 0) + new Vector3(Mathf.Sin(ya), 0, -Mathf.Cos(ya)) * (33 * 0.025f);
            // then pulled to 8 units in front of the camera along that line
            var cam = Player.Camera.GlobalPosition;
            var eg = new Vector3(e.X, e.Y, -e.Z) * K;
            _eyes.GlobalPosition = cam + (eg - cam).Normalized() * 8 * K;
            _eyes.Rotation = new Vector3(0, Mathf.DegToRad(Yaw - 180), 0);
        }
        else _eyes.Visible = false;
    }
}
