using ScpcbD.Player;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-008-1, the infected surgeon (Case NPCtype008). 0 lying against the wall, 1 getting up,
/// 2 hunting (straight at a player it can see or saw in the last 2 s, else waypoint paths; gives up
/// after 15 s out of range and goes idle), 3 swinging (0.4-1.0 injuries and infection at frame
/// 146), 4 idle under the map for six minutes, then reappearing 4-12 units away in a reachable room.
/// </summary>
public partial class Npc008 : NpcBasic
{
    /// <summary>Never lowered: gunfire doesn't kill SCP-008-1 (SCP review, 2026-11-27).</summary>
    public float HP = 120;
    /// <summary>A person it's going after when it can't see the player (the outbreak spreads).</summary>
    public Node3D? NpcTarget;
    AudioStreamPlayer3D? _breath;
    const float HideDistance = 15;

    public static readonly System.Collections.Generic.List<Npc008> All = new();
    public override void _ExitTree() => All.Remove(this);

    public override void _Ready()
    {
        All.Add(this);
        LoadModel("GFX\\npcs\\zombiesurgeon.b3d", 1);
        ObjScale = WidthScale(Obj, 0.5f);
        Speed = 2.0f / 100f;
        ObjYOffset = -0.2f;
        ObjYaw = -180;
        if (Body != "" && Anim != null) { PlaceObj(); _risen = RisenBody.Make(this, Obj, Anim, Body, BodyLie, 330, 11, 20, 29); }
        SetFrame(11);
    }

    /// <summary>Whose body this is, and how they lay (RisenBody): "" for the surgeon.</summary>
    public string Body = "", BodyLie = "";
    RisenBody? _risen; public RisenBody? Risen => _risen;
    protected override void Posed(float f) => _risen?.Pose(f, IsDead);
    /// <summary>Lies down over the corpse it gets up from (once, when it's made).</summary>
    public void LieOver(float floorY)
    {
        if (_risen == null) return; Yaw = 0; PlaceObj(); Anim?.SetFrame(12); if (_risen.Over(floorY) is not { } o) return;
        Yaw = o.yaw; PlaceObj(); GlobalPosition = o.at with { Y = floorY + 0.21f * K }; Velocity = Vector3.Zero; DropSpeed = 0; State = 1; SetFrame(11);
    }

    /// <summary>Test and event room: out of its bed and after somebody.</summary>
    public void Up(float yaw) { State = 2; State2 = 70 * 2; Yaw = yaw; }

    protected override void Tick()
    {
        // the model faces backwards along the collider
        float prev = Frame;
        if (IsDead) { _breath?.Stop(); Animate(344, 363, 0.5f, false); return; }
        Obj.Visible = State != 4;
        switch ((int)State)
        {
            case 0: SetFrame(11); break;
            case 1: Animate(11, 32, 0.1f, false); if (Frame >= 29) State = 2; break;
            case 2:
            {
                int see = SeesPlayer();
                if (see == 1 || State2 > 0)
                {
                    State2 = see == 1 ? 70 * 2 : Mathf.Max(State2 - 1, 0);
                    Yaw = CurveAngle(YawTo(B, PB), Yaw, 20);
                    Animate(64, 93, CurrSpeed * 30);
                    CurrSpeed = Units.CurveValue(Speed * 0.7f, CurrSpeed, 20);
                    MoveForward(CurrSpeed);
                    if (Shafts.Apart(B, PB) < 1.0f && DeltaYawToPlayer() <= 60) State = 3;
                    PathTimer = 0; PathStatus = 0; PathLocation = 0; State3 = 0;
                }
                else
                {
                    if (NpcTarget != null && IsInstanceValid(NpcTarget))
                    {
                        var tb = new Vector3(NpcTarget.GlobalPosition.X / K, NpcTarget.GlobalPosition.Y / K, -NpcTarget.GlobalPosition.Z / K);
                        Yaw = CurveAngle(YawTo(B, tb), Yaw, 20);
                        Animate(64, 93, CurrSpeed * 30);
                        CurrSpeed = Units.CurveValue(Speed * 0.7f, CurrSpeed, 20);
                        MoveForward(CurrSpeed);
                    }
                    else if (PathStatus == 1)
                    {
                        Animate(64, 93, CurrSpeed * 30);
                        FollowPath(Speed * 0.7f);
                    }
                    else
                    {
                        Animate(323, 344, 0.2f);
                        CurrSpeed = 0;
                        if (PathTimer < 70 * 5) PathTimer += Rnd(1, 2 + 2 * ScpcbD.Core.Difficulty.Aggressive);
                        else { PathStatus = FindPath(PB); PathTimer = 0; }
                    }
                    if (Shafts.Apart(B, PB) > HideDistance)
                    {
                        if (State3 < 70 * (15 + 10 * ScpcbD.Core.Difficulty.Aggressive)) State3 += 1;
                        else { State3 = 70 * 6 * 60; State = 4; }
                    }
                }
                if (CurrSpeed > 0.005f && ((prev < 80 && Frame >= 80) || (prev > 92 && Frame < 65)))
                    Sfx.Play3D(this, $"SFX\\Step\\Step{Rand(1, 8)}.ogg", 8, Rnd(0.3f, 0.5f));
                Breathe();
                break;
            }
            case 3:
                Animate(126, 165, 0.4f, false);
                if (Frame >= 146 && prev < 146)
                {
                    if (Shafts.Apart(B, PB) < 1.1f && DeltaYawToPlayer() <= 60)
                    {
                        Sfx.Play2D(this, $"SFX\\Character\\D9341\\Damage{Rand(6, 9)}.ogg");
                        Player.HurtBy(DeathKind.Zombie, GlobalPosition).Injuries += Rnd(0.4f, 1.0f);
                        Player.Infect += 1 + ScpcbD.Core.Difficulty.Aggro;
                        Player.DeathMsg = "Subject D-9341. Cause of death: multiple lacerations and severe blunt force trauma caused by [DATA EXPUNGED], who was infected with SCP-008. Said subject was located by Nine-Tailed Fox and terminated.";
                    }
                }
                else if (Frame >= 164)
                {
                    if (Shafts.Apart(B, PB) < 1.1f && DeltaYawToPlayer() <= 60) SetFrame(126);
                    else State = 2;
                }
                break;
            case 4:
                // (CB sets State3 to six minutes here but never reads it; Idle stays 0)
                _breath?.Stop();
                DropSpeed = 0;
                PlaceAt(new Vector3(0, 500, 0));
                if (PlayerReachable() && Rand(1, 50 - 20 * ScpcbD.Core.Difficulty.Aggressive) == 1)
                {
                    var me = B; var pl = PB;
                    foreach (var w in Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).All)
                    {
                        if (w.Door != null || w.Room == null || Rand(1, 3) != 1) continue;
                        float roomDist = new Vector2(w.Room.X - pl.X, w.Room.Z - pl.Z).Length();
                        if (roomDist >= HideDistance) continue;
                        if (new Vector3(w.Room.X, w.Room.Y, w.Room.Z).DistanceTo(me) >= Shafts.Apart(me, pl)) continue;
                        float x = Mathf.Abs(me.X - w.B.X), z = Mathf.Abs(me.Z - w.B.Z);
                        if (x < 12 && x > 4 && z < 12 && z > 4 && roomDist > 4)
                        {
                            PlaceAt(w.B + new Vector3(0, 0.25f, 0));
                            PathStatus = 0; PathTimer = 0; PathLocation = 0;
                            break;
                        }
                    }
                    State = 2; State3 = 0;
                }
                break;
        }
    }

    void Breathe()
    {
        if (_breath == null)
        {
            _breath = new AudioStreamPlayer3D { AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled };
            if (Sfx.Get("SFX\\SCP\\049\\0492Breath.ogg") is AudioStreamOggVorbis s) { s = (AudioStreamOggVorbis)s.Duplicate(); s.Loop = true; _breath.Stream = s; }
            AddChild(_breath);
        }
        if (!_breath.Playing) _breath.Play();
        _breath.VolumeDb = Mathf.LinearToDb(Mathf.Max(1 - Shafts.Apart(B, PB) / 10f, 0.0001f));
    }
}
