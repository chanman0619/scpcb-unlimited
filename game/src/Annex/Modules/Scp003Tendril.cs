using Godot;
using ScpcbD.Core;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// One SCP-003-1 tendril, animated like SCP-035's chamber tentacles (user request 2026-12-08): CB's
/// 035tentacle.b3d in the motherboard's circuit skin. Bursts up out of the floor (frames 283-389),
/// sways and slowly turns toward a player close by (33-174), lashes at one in reach (2-32) and grabs
/// them, and sinks back into the floor (389-283) when the radiation burst kills the growth.
/// States: 0 hidden, 1 emerging, 2 swaying, 3 lashing, 4 retracting.
/// </summary>
public partial class Scp003Tendril : NpcBasic
{
    public Scp003 Owner = null!;
    /// <summary>Size relative to a 035 tentacle (the late growth is bigger).</summary>
    public float Size = 1;
    /// <summary>Position in the module (for contact checks).</summary>
    public Vector3 Local;
    float _speed, _cd;
    static Material? _skin;

    public bool Out => State is 1 or 2 or 3;
    // the growth is solid: once up, a tendril can't be walked through (user, 2026-12-08)
    StaticBody3D _solid = null!;

    public override void _Ready()
    {
        LoadModel("GFX\\NPCs\\035tentacle.b3d", 0.065f * Size, 0.2f, false);
        UseGravity = false;
        ObjPitch = -90; ObjYaw = -180;
        _skin ??= AnnexMesh.Tex("board.png", 1f, 1f, 0, new Color(0.72f, 0.8f, 0.58f));
        Skin(Obj);
        _speed = Rnd(0.2f, 0.34f);
        Yaw = Rnd(0, 360);
        SetFrame(283);
        ((Node3D)this).Visible = false;
        _solid = new StaticBody3D { CollisionLayer = 0, CollisionMask = 0 };
        _solid.AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.22f * Size, Height = 2.2f * Size }, Position = new Vector3(0, 1.1f * Size, 0) });
        AddChild(_solid);
        AddCollisionExceptionWith(_solid);
    }

    bool _solidOn;
    public override void _Process(double delta) { if (Out != _solidOn) { _solidOn = Out; _solid.CollisionLayer = Out ? 1u : 0u; } }

    static void Skin(Node n)
    {
        if (n is MeshInstance3D m) m.MaterialOverride = _skin;
        foreach (var c in n.GetChildren()) Skin(c);
    }

    /// <summary>Burst up out of the floor (quietly: a dozen of these come up over a few minutes).</summary>
    public void Emerge(bool instant = false)
    {
        if (State is 1 or 2 or 3) return;
        ((Node3D)this).Visible = true;
        if (instant) { State = 2; SetFrame(Rnd(33, 174)); return; }
        State = 1; SetFrame(284);
        Sfx.Play3D(this, "SFX\\Room\\035Chamber\\TentacleSpawn.ogg", 7, 0.6f);
    }

    /// <summary>Sink back into the floor (the spawn animation played backwards).</summary>
    public void Retract()
    {
        if (State is 0 or 4) return;
        if (Frame < 283) SetFrame(389);
        State = 4;
    }

    protected override void Tick()
    {
        if (_cd > 0) _cd--;
        if (State == 0) { Dormant = true; return; }
        var me = B; var pl = PB;
        float dist = new Vector2(me.X - pl.X, me.Z - pl.Z).Length();
        float reach = 1.6f * Size;
        switch ((int)State)
        {
            case 1:
                Animate(283, 389, _speed, false);
                if (Frame > 388) { State = 2; SetFrame(Rnd(33, 60)); }
                break;
            case 2:
                Animate(33, 174, _speed);
                if (dist < 6) Yaw = CurveAngle(YawTo(me, pl), Yaw, 40);
                if (dist < reach && DeltaYawToPlayer() < 35 && _cd <= 0 && Owner.CanGrab)
                {
                    State = 3; SetFrame(2);
                    Sfx.Play3D(this, $"SFX\\Room\\035Chamber\\TentacleAttack{Rand(1, 2)}.ogg", 8);
                }
                break;
            case 3:
            {
                Yaw = CurveAngle(YawTo(me, pl), Yaw, 10);
                float prev = Frame;
                Animate(2, 32, 0.35f, false);
                if (prev < 5 && Frame >= 5 && dist < reach && Owner.CanGrab) Owner.Grab();
                if (Frame >= 32) { State = 2; SetFrame(173); _cd = 70 * 3; }
                break;
            }
            case 4:
                Animate(389, 283, -_speed * 1.6f, false);
                if (Frame <= 283.5f) { State = 0; ((Node3D)this).Visible = false; }
                break;
        }
    }
}
