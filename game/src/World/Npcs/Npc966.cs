using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-966 (Case NPCtype966): only visible through night vision. Idles, "echoes" (blurs the view
/// and makes you tired: blink and stamina effects), stares, wanders, and once you've been out of
/// stamina for 5 seconds every instance hunts you (state 8) and slashes within 1 unit (state 10).
/// Without goggles you only get the feeling something is next to you.
/// </summary>
public partial class Npc966 : NpcBasic, IShootable, IMeleeable
{
    // ---------------------------------------------------------------- killable (user 2026-12-20)
    // The player hurts it only while it's visible to them (night vision on, within HideDistance): PlayerGun and Melee
    // check SeenByPlayer / Alive. NPCs need night vision of their own (NpcHuman.Shoot966).

    public float Hp = 150;
    public bool Dead { get; private set; }
    public string ScpNumber => "966";
    public bool SeenByPlayer => !Dead && IsInsideTree() && Obj.Visible && (!Held || HeldLayers == 1);
    public Node3D Body => this;
    public bool Alive => SeenByPlayer;
    public float ChestHeight => 0.9f;

    public void Shot(float dmg) => Hit(dmg);
    public void Punched(bool shove, Vector3 from) => Hit(shove ? 3 : 10);

    void Hit(float dmg)
    {
        if (Dead) return;
        Hp -= dmg;
        if (Hp > 0) { if (State < 8) State = 8; return; }   // hurt: it hunts
        bool seen = SeenByPlayer && GlobalPosition.DistanceTo(Player.GlobalPosition) < 12;
        Dead = true;
        All.Remove(this);
        IMeleeable.All.Remove(this);
        CollisionLayer = 0;   // bullets, people and the player go through the body
        CurrSpeed = 0; State = 0; _deathT = 0;
        Sfx.Play3D(this, $"SFX\\SCP\\966\\Echo{Rand(1, 3)}.ogg", 12);
        if (seen) Messages.Show("The thin grey shape in the goggles shudders, folds at the knees and goes down. It doesn't get up.", 70 * 5);
    }

    // ---------------------------------------------------------------- death (user 2026-12-20: "give 966 a death animation")
    // CB's model has no death frames: a jolt (its echo-recoil frames, sped up), then the body pitches forward stiffly
    // from the feet under gravity, bounces once and lies there - only visible through night vision, like it was alive.

    float _deathT;
    const float JoltEnd = 22, FallTime = 34;

    /// <summary>Held or ridden by SCP-158's work: still only there through night vision.</summary>
    public void Unseen(bool goggles) => Obj.Visible = goggles;

    void DeathTick()
    {
        _deathT += 1;
        var me = B;
        Obj.Visible = Player.WearingNightVision > 0 && me.DistanceTo(PB) < HideDistance;
        if (_deathT <= JoltEnd) { Animate(214, 257, 0.9f, false); return; }   // hit: the head snaps back, the arms jerk
        float t = Mathf.Min((_deathT - JoltEnd) / FallTime, 1);
        float fall = t * t;   // a dead weight speeding up
        float bounce = _deathT - JoltEnd > FallTime ? Mathf.Max(0, Mathf.Sin((_deathT - JoltEnd - FallTime) / 10f * Mathf.Pi)) * 7 * Mathf.Exp(-(_deathT - JoltEnd - FallTime) / 12f) : 0;
        ObjPitch = -90 + 90 * fall - bounce;
        ObjYOffset = -0.2f + 0.175f * fall;   // lying, it rests on the floor rather than in it (the model pivots above its feet: measured 0.19 m low)
        if (Mathf.Abs(t - 1) < 0.001f && _deathT - JoltEnd - FallTime == 1) Sfx.Play3D(this, "SFX\\General\\BodyFall.ogg", 10);
        if (_deathT > JoltEnd + FallTime + 60) Dormant = true;   // settled: no more physics work
    }

    public static readonly System.Collections.Generic.List<Npc966> All = new();
    const float HideDistance = 15;

    public override void _Ready()
    {
        LoadModel("GFX\\npcs\\scp-966.b3d", 0.5f / 40f);
        Speed = 1.0f / 100f;
        ObjPitch = -90; ObjYOffset = -0.2f;
        SetFrame(15);
        // EntityFX 1: fullbright
        void Visit(Node n)
        {
            if (n is MeshInstance3D mi && mi.Mesh != null)
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                    if ((mi.GetActiveMaterial(s)?.Duplicate() as StandardMaterial3D) is { } m) { m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded; mi.SetSurfaceOverrideMaterial(s, m); }
            foreach (var c in n.GetChildren()) Visit(c);
        }
        Visit(Obj);
        All.Add(this);
        IMeleeable.All.Add(this);
    }

    public override void _ExitTree() { All.Remove(this); IMeleeable.All.Remove(this); }

    static readonly bool LogSound = System.Array.Exists(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--966kill="));
    void Echo(string kind) { if (LogSound) GD.Print($"966 sound: {Name} {kind} at frame {Frame:0}"); Sfx.Play3D(this, $"SFX\\SCP\\966\\{kind}{Rand(1, 3)}.ogg", 10); }

    float _tpCd;   // ticks until the next stalk teleport may happen
    int _crowdCheck; bool _crowded;

    protected override void Tick()
    {
        if (Dead) { DeathTick(); return; }
        if (Held) { HeldTick(); return; }   // (its event room has it: Annex/EventRooms/Ev966.cs)
        if (_tpCd > 0) _tpCd--;
        var me = B; var pl = PB;
        float dist = Shafts.Apart(me, pl);
        if (dist >= HideDistance)
        {
            Obj.Visible = false;
            // a jump closer every 45 s at most (user 2026-12-19: cooldowns on the stalk teleports)
            if (_tpCd <= 0 && Rand(1, 600) == 1) { TeleportCloser(); _tpCd = 45 * 70; }
            return;
        }
        float prev = Frame;
        if (Player.WearingNightVision == 0)
        {
            Obj.Visible = false;
            if (dist < 1 && Reload <= 0 && Messages.Timer <= 0)
            {
                Messages.Show(Rand(1, 6) switch
                {
                    1 => "You feel something breathing right next to you.",
                    2 => "\"It feels like something's in this room with me.\"",
                    3 => "You feel like something is here with you, but you do not see anything.",
                    4 => "\"Is my mind playing tricks on me or is there someone else here?\"",
                    5 => "You feel like something is following you.",
                    _ => "You can feel something near you, but you are unable to see it. Perhaps its time is now.",
                }, 8 * 70);
                Reload = 20 * 70;
            }
            Reload -= 1;
        }
        else Obj.Visible = true;

        if (State3 > 5 * 70)
        {
            if (State3 < 1000) foreach (var n2 in All) n2.State3 = 1000;
            State = Mathf.Max(State, 8);
            State3 = 1000;
        }
        // CB: it turns on the exhausted (stamina under 10). Also on anyone who stays close in its sight - in its cell with
        // it, say - for about 5 s (user report 2026-12-20: it never attacked a player standing in its cell)
        bool crowded = dist < 4 && Player.KillTimer >= 0 && (_crowdCheck = (_crowdCheck + 1) % 10) == 0 ? (_crowded = Visible(me, pl)) : dist < 4 && _crowded;
        if (Player.Stamina < 10 || crowded) State3 += 1;
        else if (State3 < 900) State3 = Mathf.Max(State3 - 0.2f, 0);
        if (State != 10) LastDist = 0; // LastSeen
        // someone nearer than the player (user design 2026-12-10): hunted the same way
        if (Player.Unhunted || Player.Decoyed) { dist = 9999; State3 = Mathf.Min(State3, 900); }   // SCP-156
        var prey = _prey.Pick(me, dist, 8);
        if (prey != null) { pl = prey.B + new Vector3(0, 0.3f, 0); dist = Shafts.Apart(me, pl); if (State is 5 or 6) State = 8; }

        switch ((int)State)
        {
            case 0:
                if (Frame > 556)
                {
                    Animate(628, 652, 0.25f, false);
                    if (Frame > 651) SetFrame(2);
                }
                else
                {
                    Animate(2, 214, 0.25f, false);
                    if (Frame > 213) State = Rand(1, 3) == 1 && dist < 4 ? Rand(1, 4) : Rand(5, 6);
                    if (dist < 2) State = Rand(1, 4);
                }
                CurrSpeed = Units.CurveValue(0, CurrSpeed, 10);
                MoveForward(CurrSpeed);
                break;
            case 1: case 2:
                Animate(214, 257, 0.25f, false);
                if (Frame > 256) State = 0;
                if (Frame > 228 && prev <= 228) Echo("Echo");
                Yaw = CurveAngle(YawTo(me, pl), Yaw, 20);
                if (State3 < 900 && prey == null)
                {
                    Drinks.BlurTimer = (Mathf.Sin(Mathf.DegToRad(Time.GetTicksMsec() / 50f)) + 1) * 200 / Mathf.Max(dist, 0.01f);
                    if (Player.WearingNightVision > 0) ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A966);
                    if (Player.Wearing714 == 0 && Player.WearingGasMask < 3 && Player.WearingHazmat < 3 && dist < 16)
                    {
                        Player.BlinkEffect = Mathf.Max(Player.BlinkEffect, 1.5f);
                        Player.BlinkEffectTimer = 1000;
                        Player.StaminaEffect = 2.0f;
                        Player.StaminaEffectTimer = 1000;
                    }
                }
                break;
            case 3: case 4:
                if (State == 3) { Animate(257, 332, 0.25f, false); if (Frame > 331) State = 0; }
                else { Animate(332, 457, 0.25f, false); if (Frame > 456) State = 0; }
                // once at each of these frames (the 354 one had no edge check: the clip restarted every tick to 457 - user report 2026-12-20)
                if ((Frame > 271 && prev <= 271) || (Frame > 354 && prev <= 354) || (Frame > 314 && prev <= 314) || (Frame > 301 && prev <= 301)) Echo("Idle");
                Yaw = CurveAngle(YawTo(me, pl), Yaw, 20);
                break;
            case 5: case 6: case 8:
                if (Frame < 580 && Frame > 214) Animate(556, 580, 0.25f, false);
                else
                {
                    if (CurrSpeed >= 0.005f) Animate(580, 628, CurrSpeed * 25);
                    else Animate(2, 214, 0.25f);
                    if (State == 8 && dist < 32) Hunt(me, pl, dist);
                    else
                    {
                        if (Time.GetTicksMsec() > State2 && dist < 16)
                        {
                            // turn away from walls ahead
                            float ya = Mathf.DegToRad(Yaw + 90);
                            var ahead = me + new Vector3(Mathf.Cos(ya), 0, Mathf.Sin(ya)) * 1.5f;
                            if (!Visible(me, ahead)) Angle = Yaw + Rnd(80, 110);
                            State2 = Time.GetTicksMsec() + 1000;
                            if (Rand(1, 5) == 1) State = 0;
                        }
                        CurrSpeed = Units.CurveValue(Speed * 0.5f, CurrSpeed, 20);
                    }
                    if ((prev < 604 && Frame >= 604) || (prev < 627 && Frame >= 627))
                        Sfx.Play3D(this, $"SFX\\Step\\SCP\\StepSCP{Rand(1, 4)}.ogg", 7, Rnd(0.5f, 0.7f));
                    Yaw = CurveAngle(Angle, Yaw, 10);
                    MoveForward(CurrSpeed);
                }
                break;
            case 10:
                if (LastDist == 0) { Echo("Echo"); LastDist = 1; }
                if (Frame > 557)
                {
                    Animate(628, 652, 0.25f, false);
                    if (Frame > 651) SetFrame(Rand(1, 3) switch { 1 => 458, 2 => 488, _ => 518 });
                }
                else if (Frame <= 487) { Animate(458, 487, 0.3f, false); if (Frame > 486) State = 8; }
                else if (Frame <= 517) { Animate(488, 517, 0.3f, false); if (Frame > 516) State = 8; }
                else { Animate(518, 557, 0.3f, false); if (Frame > 556) State = 8; }
                if (dist < 1 && ((Frame > 470 && prev <= 470) || (Frame > 500 && prev <= 500) || (Frame > 527 && prev <= 527)))
                {
                    Sfx.Play3D(this, $"SFX\\General\\Slash{Rand(1, 2)}.ogg", 10);
                    if (prey != null) { prey.Hurt(Rnd(12, 22)); if (prey.IsDead) NpcHuman.WitnessKill(prey, this); }
                    else Player.HurtBy(DeathKind.Slash, GlobalPosition).Injuries += Rnd(0.5f, 1.0f);
                }
                Angle = YawTo(me, pl);
                Yaw = CurveAngle(Angle, Yaw, 30);
                break;
        }
    }

    readonly ScpPrey _prey = new("966");

    void Hunt(Vector3 me, Vector3 pl, float dist)
    {
        if (PathTimer <= 0) { PathStatus = FindPath(pl); PathTimer = 40 * 10; CurrSpeed = 0; }
        PathTimer = Mathf.Max(PathTimer - 1, 0);
        if (!Visible(me, pl))
        {
            if (PathStatus == 2) { CurrSpeed = 0; SetFrame(2); }
            else if (PathStatus == 1)
            {
                if (PathLocation >= 20 || Path[PathLocation] == null)
                {
                    if (PathLocation > 19) { PathLocation = 0; PathStatus = 0; } else PathLocation++;
                }
                else
                {
                    var w = Path[PathLocation]!;
                    Angle = YawTo(me, w.B);
                    float d2 = me.DistanceTo(w.B);
                    bool ok = true;
                    if (d2 < 0.8f)
                    {
                        if (w.Door != null && Facility.DoorFor(w.Door) is { } door && door.IsElevatorDoor == 0)
                        {
                            if ((door.Locked || w.Door.KeyCard != 0 || w.Door.Code != "") && !door.Open) ok = false;
                            else if (!door.Open) door.Use(null, false);
                        }
                        if (d2 < 0.3f) PathLocation++;
                    }
                    if (!ok) { PathStatus = 0; PathLocation = 0; PathTimer = 40 * 10; }
                }
                CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 10);
            }
            else CurrSpeed = Units.CurveValue(0, CurrSpeed, 10);
        }
        else
        {
            Angle = YawTo(me, pl);
            CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 10);
            if (dist < 1) State = 10;
        }
    }
}
