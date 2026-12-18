using ScpcbD.Player;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-1499-1 (Case NPCtype1499). Roles (PrevState): 0 the wandering crowd, 1 a guard of the
/// king's court, 2 the king, 3 a pair talking to each other. State 0 idles, wanders, pairs off
/// to talk; spotting the player within 10 units makes every other wanderer attack; 1 attacks,
/// 2 screams first, 3 slashes (0.75-1.5 injuries, dead past 10), 4 stands in front of you.
/// </summary>
public partial class Npc1499 : NpcBasic
{
    public static readonly System.Collections.Generic.List<Npc1499> All = new();
    static int _nextId;
    public int Id;
    public int PrevState;
    public Npc1499? Target;
    const float HideDistance = 15;
    /// <summary>Set when a wanderer is attacking: the event plays 1499Danger.</summary>
    public static bool Danger;
    public static bool InDimension(Facility f) => f.PlayerRoom?.Template.Name == "dimension1499";

    public override void _Ready()
    {
        Id = ++_nextId;
        LoadModel("GFX\\npcs\\1499-1.b3d", 0.08f / 4f * Rnd(0.8f, 1.0f));
        Speed = 1.5f / 100f * Rnd(0.9f, 1.1f);
        ObjYaw = -180; ObjYOffset = -0.2f;
        AlwaysGravity = true;
        void Visit(Node n)
        {
            if (n is MeshInstance3D mi && mi.Mesh != null)
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                    if ((mi.GetActiveMaterial(s)?.Duplicate() as StandardMaterial3D) is { } m) { m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded; mi.SetSurfaceOverrideMaterial(s, m); }
            foreach (var c in n.GetChildren()) Visit(c);
        }
        Visit(Obj);
        All.Add(this);
    }

    public override void _ExitTree() => All.Remove(this);

    /// <summary>The king's texture (GFX\npcs\1499_King.jpg).</summary>
    public void SetTexture(string cbPath)
    {
        var mat = new StandardMaterial3D { AlbedoTexture = TextureCache.Load(GamePaths.Resolve(cbPath)), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        void Visit(Node n) { if (n is MeshInstance3D mi) mi.MaterialOverride = mat; foreach (var c in n.GetChildren()) Visit(c); }
        Visit(Obj);
    }

    void Say(string file, float range = 20) => Sfx.Play3D(this, $"SFX\\SCP\\1499\\{file}.ogg", range);

    void IdleFrame()
    {
        switch (Rand(0, 2)) { case 0: SetFrame(296); break; case 1: SetFrame(856); break; default: SetFrame(905); break; }
    }

    protected override void Tick()
    {
        float prev = Frame;
        float dist = B.DistanceTo(PB);
        if (dist >= HideDistance * 3) { Obj.Visible = false; Dormant = IsOnFloor() || DropSpeed == 0; return; }
        Obj.Visible = true;
        if (PrevState == 0 && (State == 0 || State == 2))
            foreach (var n2 in All)
                if (n2 != this && n2.State != 0 && n2.State != 2 && n2.PrevState == 0) { State = 1; State2 = 0; break; }

        switch ((int)State)
        {
            case 0: Idle(dist); break;
            case 1:
                if (InDimension(Facility) && PrevState == 0) Danger = true; // ShouldPlay = 19
                Yaw = CurveAngle(YawTo(B, PB), Yaw, 20);
                if (State2 == 0)
                {
                    if (PrevState == 1) { CurrSpeed = Units.CurveValue(Speed * 2, CurrSpeed, 10); if (Target != null) Target.State = 1; }
                    else CurrSpeed = Units.CurveValue(Speed * 1.75f, CurrSpeed, 10);
                    if (Id % 2 == 0) Animate(1, 62, CurrSpeed * 28); else Animate(100, 167, CurrSpeed * 28);
                }
                if (dist < 0.75f)
                {
                    if (Id % 2 == 0 || State3 == 1 || PrevState is 1 or 3 or 4)
                    {
                        State2 = Rand(1, 2);
                        State = 3;
                        SetFrame(State2 == 1 ? 63 : 168);
                    }
                    else State = 4;
                }
                break;
            case 2:
                CurrSpeed = 0;
                Animate(203, 295, 0.1f, false);
                if (Frame > 294) State = State2;
                break;
            case 3:
                CurrSpeed = Units.CurveValue(0, CurrSpeed, 5);
                if (State2 == 1)
                {
                    Animate(63, 100, 0.6f, false);
                    if (prev < 89 && Frame >= 89) Slash(dist);
                    else if (Frame >= 99) { State2 = 0; State = 1; }
                }
                else
                {
                    Animate(168, 202, 0.6f, false);
                    if (prev < 189 && Frame >= 189) Slash(dist);
                    else if (Frame >= 201) { State2 = 0; State = 1; }
                }
                break;
            case 4:
                CurrSpeed = Units.CurveValue(0, CurrSpeed, 5);
                Animate(296, 320, 0.2f);
                Yaw = CurveAngle(YawTo(B, PB), Yaw, 20);
                if (dist > 0.85f) State = 1;
                break;
        }
        MoveForward(CurrSpeed);
    }

    void Slash(float dist)
    {
        if (dist > 0.85f || DeltaYawToPlayer() > 60) return;
        Player.HurtBy(DeathKind.Zombie, GlobalPosition).Injuries += Rnd(0.75f, 1.5f);
        Sfx.Play3D(this, $"SFX\\General\\Slash{Rand(1, 2)}.ogg", 10);
        if (Player.Injuries <= 10) return;
        Player.KillAs(DeathKind.Zombie, GlobalPosition, InDimension(Facility)
            ? "All personnel situated within Evacuation Shelter LC-2 during the breach have been administered Class-B amnestics due to Incident 1499-E. The Class D subject involved in the event died shortly after being shot by Agent [REDACTED]."
            : "An unidentified male and a deceased Class D subject were discovered in [REDACTED] by the Nine-Tailed Fox. The man was described as highly agitated and seemed to only speak Russian. He's been taken into a temporary holding area at [REDACTED] while waiting for a translator to arrive.");
    }

    void Idle(float dist)
    {
        if (PrevState == 0)
        {
            if (CurrSpeed == 0)
            {
                if (Reload == 0)
                {
                    if (State2 < 500 * Rnd(1, 3)) { CurrSpeed = 0; State2 += 1; }
                    else CurrSpeed += 0.0001f;
                }
                else if (State2 < 1500) { CurrSpeed = 0; State2 += 1; }
                else
                {
                    // the conversation's over
                    if (Target != null)
                    {
                        Target.Target = null;
                        Target.Reload = 0;
                        Target.Angle += Rnd(-45, 45);
                        Target = null;
                        Reload = 0;
                        Angle += Rnd(-45, 45);
                    }
                    CurrSpeed += 0.0001f;
                }
            }
            else
            {
                if (Target != null) State2 = 0;
                if (State2 < 10000 * Rnd(1, 3)) { CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 10); State2 += 1; }
                else CurrSpeed = Units.CurveValue(0, CurrSpeed, 50);
                Yaw = CurveAngle(Angle, Yaw, 10);
                if (Target == null)
                {
                    if (Rand(1, 200) == 1) Angle += Rnd(-45, 45);
                    float ya = Mathf.DegToRad(Yaw);
                    var ahead = B + new Vector3(-Mathf.Sin(ya), 0, Mathf.Cos(ya)) * 1.5f;
                    if (!Visible(B, ahead)) Angle = Yaw + Rnd(80, 110);
                }
                else
                {
                    Angle = YawTo(B, Target.B);
                    if (B.DistanceTo(Target.B) < 1.5f)
                    {
                        // they stop to talk
                        CurrSpeed = 0; Target.CurrSpeed = 0;
                        Reload = 1; Target.Reload = 1;
                        IdleFrame(); Target.IdleFrame();
                    }
                }
            }
        }
        else Yaw = CurveAngle(Angle, Yaw, 10);

        if (CurrSpeed == 0)
        {
            if (Reload == 0 && PrevState != 2) Animate(296, 320, 0.2f);
            else if (Reload == 0 && PrevState == 2)
            {
                if (Frame <= 532.5f) Animate(509, 533, 0.2f, false);
                else if (Frame > 533.5f && Frame <= 600.5f) Animate(534, 601, 0.2f, false);
                else SetFrame(Rand(0, 1) == 0 ? 509 : 534);
            }
            else if (PrevState == 2)
            {
                Animate(713, 855, 0.2f, false);
                if (Frame > 833.5f) Yaw = CurveAngle(YawTo(B, PB), Yaw, 10);
            }
            else if (PrevState == 1)
            {
                Animate(602, 712, 0.2f, false);
                if (Frame > 711.5f) Reload = 0;
            }
            else
            {
                if (Frame <= 319.5f) Animate(296, 320, 0.2f, false);
                else if (Frame > 320.5f && Frame < 903.5f) Animate(856, 904, 0.2f, false);
                else if (Frame > 904.5f && Frame < 952.5f) Animate(905, 953, 0.2f, false);
                else IdleFrame();
            }
        }
        else
        {
            if (Id % 2 == 0) Animate(1, 62, CurrSpeed * 28); else Animate(100, 167, CurrSpeed * 28);
            if (PrevState == 0 && Target == null && Rand(1, 1200) == 1)
                foreach (var n2 in All)
                    if (n2 != this && n2.Target == null && n2.PrevState == 0 && B.DistanceTo(n2.B) < 20)
                    {
                        Target = n2; n2.Target = this;
                        n2.CurrSpeed += 0.0001f;
                        break;
                    }
        }

        if (Target == null && PrevState == 0)
        {
            if (Rand(1, 5000) == 1)
            {
                State = 2; State2 = 0;
                if (dist < 20) Say($"Idle{Rand(1, 4)}");
            }
            if (Id % 2 == 0 && dist < 10 && Visible(B, PB))
            {
                // it's seen you
                State = 2;
                if (dist < 5)
                {
                    Say("Triggered");
                    State2 = 1;
                    foreach (var n2 in All) if (n2 != this && n2.PrevState == 0) { n2.State = 1; n2.State2 = 0; }
                }
                else State2 = 0;
                SetFrame(203);
            }
        }
        else if (PrevState == 1 && dist < 4 && Visible(B, PB))
        {
            Say("Triggered");
            State = 1;
            SetFrame(203);
        }
    }
}
