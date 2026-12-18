using Godot;
using ScpcbD.Core;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-513-1 (Case NPCtype5131), called by ringing SCP-513: it appears now and then 3-9 units
/// away on a waypoint outside your room, a twitching double beside it, watches you (a bell rings
/// when you notice it) and drifts away along the waypoints when you come close, before vanishing.
/// It passes through walls.
/// </summary>
public partial class Npc5131 : NpcBasic
{
    public static Npc5131? Current;
    Node3D _ghost = null!;
    ModelAnimator? _ghostAnim;
    float _prevX, _prevZ;
    int _look; // PrevState: which pair of animations it uses
    bool _seen;

    public override void _Ready()
    {
        LoadModel(@"GFX\npcs\bll.b3d", 1, 0.2f, false);
        ObjScale = WidthScale(Obj, 1.8f);
        UseGravity = false;
        CollisionMask = 0;
        var abs = GamePaths.Resolve(@"GFX\npcs\bll.b3d");
        _ghost = ModelBuilder.Instantiate(abs) ?? new Node3D();
        void Fade(Node n)
        {
            if (n is MeshInstance3D mi && mi.Mesh != null)
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                    if ((mi.GetActiveMaterial(s)?.Duplicate() as StandardMaterial3D) is { } m)
                    { m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha; m.AlbedoColor = new Color(m.AlbedoColor, 0.6f); mi.SetSurfaceOverrideMaterial(s, m); }
            foreach (var c in n.GetChildren()) Fade(c);
        }
        Fade(_ghost);
        AddChild(_ghost);
        if (ModelBuilder.GetData(abs) is { } md) _ghostAnim = ModelAnimator.For(_ghost, md);
        Idle = true;
        Current = this;
    }

    public override void _ExitTree() { if (Current == this) Current = null; }

    void Bell() => Sfx.Play2D(this, $@"SFX\SCP\513\Bell{Rand(2, 3)}.ogg");

    bool Noticed() => InView(B) && Visible(PB, B);

    protected override void Tick()
    {
        if (Facility.PlayerRoom?.Template.Name == "pocketdimension") return;
        var graph = Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState);
        if (Idle)
        {
            Obj.Visible = false; _ghost.Visible = false;
            if (Rand(1, 200) != 1) return;
            var pl = PB;
            foreach (var w in graph.All)
            {
                if (w.Room == Facility.PlayerRoom) continue;
                float x = Mathf.Abs(pl.X - w.B.X), z = Mathf.Abs(pl.Z - w.B.Z);
                if (x <= 3 || x >= 9 || z <= 3 || z >= 9) continue;
                PlaceAt(w.B);
                Obj.Visible = true; _ghost.Visible = true;
                _seen = false;
                Path[0] = w;
                Idle = false;
                State2 = Rand(15, 20) * 70;
                State = Mathf.Max(Rand(-1, 2), 0);
                _look = Rand(0, 1);
                break;
            }
            return;
        }
        float dist = B.DistanceTo(PB);
        // the double twitches about it
        _prevX = Units.CurveValue(0, _prevX, 10); _prevZ = Units.CurveValue(0, _prevZ, 10);
        if (Rand(1, 100) == 1)
        {
            if (Rand(1, 5) == 1) { _prevX = (PB.X - B.X) * 0.9f; _prevZ = (PB.Z - B.Z) * 0.9f; }
            else { _prevX = Rnd(0.1f, 0.5f); _prevZ = Rnd(0.1f, 0.5f); }
        }
        float t = Rnd(-1, 1);
        _ghost.Position = new Vector3(_prevX * t, -0.2f + Mathf.Sin(Mathf.DegToRad((Time.GetTicksMsec() / 8f - 45) % 360)) * 0.05f + 0.2f, -_prevZ * t) * K;
        _ghost.Basis = ModelBuilder.BlitzEuler(0, Yaw, 0).Scaled(Vector3.One * ObjScale * K);
        _ghostAnim?.SetFrame(Mathf.Floor(Frame));

        if (State == 0)
        {
            if (_look == 0) Animate(2, 74, 0.2f); else Animate(75, 124, 0.2f);
            if (_seen)
            {
                Yaw = CurveAngle(YawTo(B, PB), Yaw, 40);
                if (dist < 4) State = Rand(1, 2);
            }
            else if (dist < 6 && Rand(1, 5) == 1 && Noticed()) { _seen = true; Bell(); }
        }
        else
        {
            if (Path[0] == null)
            {
                foreach (var w in graph.All)
                {
                    float x = Mathf.Abs(B.X - w.B.X), z = Mathf.Abs(B.Z - w.B.Z);
                    if (x < 8 && x > 1 && z < 8 && z > 1 && PB.DistanceTo(w.B) > dist) { Path[0] = w; break; }
                }
                if (Path[0] == null) { Idle = true; State2 = 0; }
            }
            else if (B.DistanceTo(Path[0]!.B) > 1.0f)
            {
                // drifting away from you
                Yaw = CurveAngle(YawTo(B, Path[0]!.B), Yaw, 15);
                CurrSpeed = Units.CurveValue(0.05f * Mathf.Max((7 - dist) / 7, 0), CurrSpeed, 15);
                MoveForward(CurrSpeed);
                if (Rand(1, 200) == 1) MoveForward(0.5f);
            }
            else
            {
                var here = Path[0]!;
                Path[0] = null;
                for (int i = 0; i < Waypoint.MaxLinks; i++)
                {
                    if (here.Connected[i] is not { } next || PB.DistanceTo(next.B) <= dist) continue;
                    if (!_seen && Noticed()) { _seen = true; Bell(); }
                    Path[0] = next;
                    break;
                }
                if (Path[0] == null) State2 = 0;
            }
            if (State == 1) { if (_look == 0) Animate(125, 194, CurrSpeed * 20); else Animate(195, 264, CurrSpeed * 20); }
            else { if (_look == 0) Animate(2, 74, 0.2f); else Animate(75, 124, 0.2f); }
        }
        ObjYOffset = -0.2f + Mathf.Sin(Mathf.DegToRad((Time.GetTicksMsec() / 8f) % 360)) * 0.1f + 0.2f;
        if (State2 > 0)
        {
            if (dist < 4) State2 -= 4;
            State2 -= 1;
        }
        else { Path[0] = null; Idle = true; State2 = 0; }
    }
}
