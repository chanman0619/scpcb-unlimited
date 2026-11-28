using Godot;
using ScpcbD.Core;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-372, ported from UpdateNPCs (Case NPCtype372): it waits unseen, appears 1.5-2 units from the
/// player during a blink, darts around the edge of their view (always moving sideways out of it)
/// and vanishes again.
/// </summary>
public partial class Npc372 : NpcBasic
{
    public override void _Ready()
    {
        LoadModel("GFX\\npcs\\372.b3d", 1, 0.2f, false);
        ObjScale = WidthScale(Obj, 0.35f);
        UseGravity = false;
        Idle = true;
    }

    protected override void Tick()
    {
        string rn = Facility.PlayerRoom?.Template.Name ?? "";
        if (rn is "pocketdimension" or "dimension1499") return;
        if (Idle)
        {
            Obj.Visible = false;
            if (Rand(1, 50) == 1 && Player.BlinkTimer < -5 && Player.BlinkTimer > -15)
            {
                Obj.Visible = true;
                float angle = Player.YawDeg + Rnd(-90, 90), dist = Rnd(1.5f, 2.0f);
                var pl = PB;
                PlaceAt(new Vector3(pl.X - Mathf.Sin(Mathf.DegToRad(angle)) * dist, pl.Y + 0.2f, pl.Z + Mathf.Cos(Mathf.DegToRad(angle)) * dist));
                Idle = false;
                State = Rand(20, 60);
                if (Rand(1, 300) == 1) Sfx.Play3D(this, $"SFX\\SCP\\372\\Rustle{Rand(0, 2)}.ogg", 8, Rnd(0, 0.2f));
            }
            return;
        }
        ObjYOffset = 0.3f + 0.1f * Mathf.Sin(Mathf.DegToRad(Time.GetTicksMsec() / 2f));
        Animate(32, 113, 0.4f);
        if (InView(B + new Vector3(0, ObjYOffset, 0)))
        {
            ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A372);
            if (Rand(1, 30) == 1 && Visible(ToB(Player.Camera.GlobalPosition), B)) Sfx.Play3D(this, $"SFX\\SCP\\372\\Rustle{Rand(0, 2)}.ogg", 8, 0.3f);
            // dart sideways, out of sight
            float angle = WrapAngle(Player.YawDeg - YawTo(PB, B));
            Yaw = angle < 180 ? Player.YawDeg - 80 : Player.YawDeg + 80;
            var me = B;
            float a = Mathf.DegToRad(Yaw + 90);
            PlaceAt(me + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.03f);
            State -= 1;
        }
        State -= 1f / 80f;
        if (State <= 0) { Idle = true; Obj.Visible = false; }
    }

    static Vector3 ToB(Vector3 g) => new(g.X / K, g.Y / K, -g.Z / K);
}

/// <summary>
/// SCP-066, "Eric's Toy" (Case NPCtype066): wanders between waypoints while the player is far,
/// turns its strands toward a player within 8 units, then rolls at them and does one of four
/// things (a deafening blast of Beethoven, a long dimming of the lights, every nearby door flung
/// open, or a bloody slam) before rolling away.
/// </summary>
public partial class Npc066 : NpcBasic
{
    AudioStreamPlayer3D? _roll;

    public override void _Ready()
    {
        LoadModel("GFX\\NPCs\\scp-066.b3d", 0.17f / 2.5f); // NPCs.ini scale / 2.5
        Speed = 2f / 100f;
        ObjPitch = -90; ObjYOffset = -0.2f;
    }

    protected override void Tick()
    {
        var me = B; var pl = PB;
        float dist = new Vector2(pl.X - me.X, pl.Z - me.Z).Length();
        switch ((int)State)
        {
            case 0:
                if (dist > 20)
                {
                    Animate(451, 612, 0.2f);
                    if (State2 < Time.GetTicksMsec())
                    {
                        foreach (var w in Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).All)
                            if (w.Door == null && Mathf.Abs(w.B.X - me.X) < 4 && Mathf.Abs(w.B.Z - me.Z) < 4) { PlaceAt(w.B + new Vector3(0, 0.3f, 0)); break; }
                        State2 = Time.GetTicksMsec() + 5000;
                    }
                }
                else if (dist < 8) { LastDist = Rnd(1.0f, 2.5f); State = 1; }
                break;
            case 1:
                // the strands point at the player: frames 2-450 map to 0-360 degrees
                if (Frame < 451)
                {
                    float delta = Mathf.Wrap(YawTo(me, pl) - Yaw, -180, 180);
                    float angle = WrapAngle(CurveAngle(delta - 180, (Frame - 2) / 1.2445f, 15));
                    SetFrame(angle * 1.2445f + 2);
                }
                else { Animate(636, 646, 0.4f, false); if (Frame >= 646) SetFrame(2); }
                if (Rand(1, 700) == 1) Sfx.Play3D(this, $"SFX\\SCP\\066\\Eric{Rand(1, 3)}.ogg", 8);
                if (dist < 1.0f + LastDist) State = Rand(2, 3);
                break;
            case 2:
                if (Frame < 647)
                {
                    float angle = CurveAngle(0, (Frame - 2) / 1.2445f, 5);
                    angle = WrapAngle(angle);
                    SetFrame(angle < 5 || angle > 355 ? 647 : angle * 1.2445f + 2);
                }
                else if (Frame >= 683)
                {
                    if (State2 == 0) Surprise(dist);
                    State2 += 1;
                    if (State2 > 70) { State = 3; State2 = 0; }
                }
                else
                {
                    CurrSpeed = Units.CurveValue(Speed * 1.5f, CurrSpeed, 10);
                    Yaw = CurveAngle(YawTo(me, pl) - 180, Yaw, 10);
                    Animate(647, 683, CurrSpeed * 25, false);
                    MoveForward(-CurrSpeed);
                }
                break;
            case 3:
                Yaw = CurveAngle(YawTo(me, pl) + Angle - 180, Yaw, 10);
                CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 10);
                MoveForward(CurrSpeed);
                if (Rand(1, 100) == 1) Angle = Rnd(-20, 20);
                State2 += 1;
                if (State2 > 250) { Animate(684, 647, -CurrSpeed * 25, false); if (Frame <= 647) { State = 0; State2 = 0; } }
                else Animate(684, 647, -CurrSpeed * 25);
                break;
        }
        if (State > 1)
        {
            if (_roll == null || !IsInstanceValid(_roll))
            {
                _roll = new AudioStreamPlayer3D { AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled };
                if (Sfx.Get("SFX\\SCP\\066\\Rolling.ogg") is AudioStreamOggVorbis s) { s = (AudioStreamOggVorbis)s.Duplicate(); s.Loop = true; _roll.Stream = s; }
                AddChild(_roll); _roll.Play();
            }
            _roll.VolumeDb = Mathf.LinearToDb(Mathf.Max(1 - dist / 20f, 0.0001f));
        }
        else _roll?.Stop();
        if (State3 > 0)
        {
            // the lights dim around it
            State3 -= 1;
            Player.LightBlink = Mathf.Max(Player.LightBlink, Mathf.Min(State3 / 500f, 0.6f));
        }
    }

    void Surprise(float dist)
    {
        if (Rand(1, 2) == 1) Sfx.Play3D(this, $"SFX\\SCP\\066\\Eric{Rand(1, 3)}.ogg", 8);
        else Sfx.Play3D(this, $"SFX\\SCP\\066\\Notes{Rand(1, 6)}.ogg", 8);
        switch (Rand(1, 6))
        {
            case 1:
                // Beethoven's Ninth, deafeningly
                // (CB deafens for 45 s, 60 on Keter; here it lasts until SCP-500 or SCP-427 cures it.)
                // The Ninth itself is heard over the silence it leaves.
                if (Sfx.Play3D(this, "SFX\\SCP\\066\\Beethoven.ogg", 20) is { } ninth && !Player.Deaf) ninth.Bus = "Music";
                Player.Deaf = true;
                Player.CameraShake = 10;
                break;
            case 2: State3 = Rand(700, 1400); break;
            case 3:
                foreach (var d in Facility.Doors)
                    if (!d.Locked && d.Data.KeyCard == 0 && d.Data.Code == "" && Mathf.Abs(d.GlobalPosition.X / K - B.X) < 16 && Mathf.Abs(-d.GlobalPosition.Z / K - B.Z) < 16)
                        d.Use(null, false);
                break;
            case 4:
                if (Facility.PlayerRoom?.Template.DisableDecals == false)
                {
                    Player.CameraShake = 5;
                    Decals.Spawn(GetParent(), 1, new Vector3(B.X, 0.01f, B.Z), 90, Rand(0, 360), 0, 0.3f);
                    Sfx.Play2D(this, "SFX\\General\\BodyFall.ogg");
                    if (dist < 0.8f) Player.Injuries += Rnd(0.3f, 0.5f);
                }
                break;
        }
    }
}
