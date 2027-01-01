using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-035's tentacles (Case NPCtypeTentacle): bursts out of the floor when you come within 2.5
/// units, sways and tracks you, and lashes at anyone within 1.8 units it's facing (1-1.5 injuries,
/// or up to 0.5 through a hazmat suit; past 3 injuries it kills).
/// </summary>
public partial class NpcTentacle : NpcBasic
{
    const float HideDistance = 15;
    AudioStreamPlayer3D? _idle;

    public override void _Ready()
    {
        LoadModel("GFX\\NPCs\\035tentacle.b3d", 0.065f, 0.2f, false);
        UseGravity = false;
        ObjPitch = -90; ObjYaw = -180;
        SetFrame(283);
    }

    public override void _ExitTree() => _idle?.Stop();

    protected override void Tick()
    {
        var me = B; var pl = PB;
        float dist = me.DistanceTo(pl);
        if (dist >= HideDistance) return;
        float dy = DeltaYawToPlayer();
        switch ((int)State)
        {
            case 0:
                if (Frame > 283)
                {
                    Yaw = CurveAngle(YawTo(me, pl), Yaw, 25);
                    Animate(283, 389, 0.3f, false);
                    if (Frame > 388) State = 1;
                }
                else if (dist < 2.5f)
                {
                    SetFrame(284);
                    Sfx.Play2D(this, "SFX\\Room\\035Chamber\\TentacleSpawn.ogg");
                }
                break;
            case 1:
                if (_idle == null)
                {
                    _idle = new AudioStreamPlayer3D { AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled };
                    if (Sfx.Get("SFX\\Room\\035Chamber\\TentacleIdle.ogg") is AudioStreamOggVorbis s) { s = (AudioStreamOggVorbis)s.Duplicate(); s.Loop = true; _idle.Stream = s; }
                    AddChild(_idle);
                }
                if (!_idle.Playing) _idle.Play();
                _idle.VolumeDb = Mathf.LinearToDb(Mathf.Max(1 - dist / 10f, 0.0001f));
                if (dist < 1.8f && dy < 20) State = 2;
                Yaw = CurveAngle(YawTo(me, pl), Yaw, 25);
                Animate(33, 174, 0.3f);
                break;
            case 2:
                if (Frame > 33 && Frame < 174) Animate(33, 174, 2.0f, false);
                else
                {
                    Yaw = CurveAngle(YawTo(me, pl), Yaw, 10);
                    if (Frame > 33)
                    {
                        _idle?.Stop();
                        SetFrame(2);
                        Sfx.Play2D(this, $"SFX\\Room\\035Chamber\\TentacleAttack{Rand(1, 2)}.ogg");
                    }
                    Animate(2, 32, 0.3f, false);
                    if (Frame >= 5 && Frame < 6)
                    {
                        if (dist < 1.8f && dy < 20) Lash();
                        SetFrame(6);
                    }
                    else if (Frame >= 32) { State = 1; SetFrame(173); }
                }
                break;
        }
    }

    void Lash()
    {
        if (Player.WearingHazmat > 0)
        {
            Player.HurtBy(DeathKind.Whip, GlobalPosition).Injuries += Rnd(0, 0.5f);
            Sfx.Play2D(this, "SFX\\General\\BodyFall.ogg");
            return;
        }
        Drinks.BlurTimer = 100;
        Player.HurtBy(DeathKind.Whip, GlobalPosition).Injuries += Rnd(1.0f, 1.5f);
        Sfx.Play2D(this, $"SFX\\Character\\D9341\\Damage{Rand(3, 4)}.ogg");
        if (Player.Injuries <= 3) return;
        Player.KillAs(DeathKind.Whip, GlobalPosition, Facility.PlayerRoom?.Template.Name == "room2offices"
            ? "\"One large and highly active tentacle-like appendage seems to have grown outside the dead body of a researcher within office area [REDACTED]. Its level of aggression is unlike anything we've seen before - it looks like it has beaten some unfortunate Class D to death at some point during the breach.\""
            : "\"We will need more than the regular cleaning team to take care of this. Two large and highly active tentacle-like appendages seem to have formed inside the chamber. Their level of aggression is unlike anything we've seen before - it looks like they have beaten some unfortunate Class D to death at some point during the breach.\"");
    }
}
