using ScpcbD.Player;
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
        AddToGroup("npc066");
        Mood = 0;
        // the torn Experiment Log 066-Beta page lies where it starts out (in Light Containment)
        // (a new game only: a loaded save already has the page, and every load added another, 2026-12-19)
        var at = B;
        if (!ScpcbD.World.ZoneMaps.FromSave) Facility.SpawnItem("Experiment Log 066-Beta (torn page)", "adoc", at.X + 0.6f, at.Y + 0.2f, at.Z);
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
                // the first time it comes close: "Eric?" (user-approved card 2026-12-14)
                if (Mood == 0 && dist < 4.0f && !_asking) { Ask(); break; }   // CB units (~7 m): before it can roll in
                if (_asking && Ui?.DialogOpen != true) { _asking = false; Mood = 1; }   // walked off without answering
                if (_asking) break;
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
            // the lights dim around it - and something breathes, heavily, right behind the player (card 2026-12-14)
            State3 -= 1;
            Player.LightBlink = Mathf.Max(Player.LightBlink, Mathf.Min(State3 / 500f, 0.6f));
            if (State3 % 210 == 0) BreatheBehind();
        }
        TickBee();
    }

    // ---------------------------------------------------------------- user-approved additions (card 2026-12-14)

    /// <summary>0 not asked yet; 1 hostile (said no, or the lie was seen through); 2 believed you were Eric.</summary>
    public static int Mood;
    bool _asking;
    static readonly int[] HappyBirthday = { 1, 1, 2, 1, 4, 3 };
    static readonly System.Collections.Generic.List<int> _plucked = new();
    Node3D? _bee;
    float _beeT;

    static ScpcbD.Annex.AnnexUi? Ui => ScpcbD.Annex.Annex.Current?.Ui;

    void Ask()
    {
        if (Ui == null || Ui.DialogOpen) return;
        _asking = true;
        Sfx.Play3D(this, $"SFX\\SCP\\066\\Eric{Rand(1, 3)}.ogg", 8);
        Ui.ShowDialog("SCP-066", "The knot of red strands rolls to a stop a few steps away and turns its loose ends up at you. A small, wet, hopeful voice: \"Eric?\"",
            new[] { "\"Yes. I'm Eric.\"", "\"No.\"" }, i =>
        {
            _asking = false;
            if (i == 0 && Rand(1, 3) == 1)
            {
                Mood = 2;
                ScpcbD.Core.Messages.Show("\"Eric!\" It trembles all over. Something is pushed out from between the strands for you.", 70 * 5);
                Gift();
            }
            else if (i == 0)
            {
                Mood = 1;
                ScpcbD.Core.Messages.Show("It goes very still. \"...not Eric.\" The strands all point at you at once.", 70 * 4);
                Worst();
            }
            else Mood = 1;
            State = Rand(2, 3);
        });
    }

    /// <summary>A pre-incident gift for "Eric": a cupcake, a kitten, or the scissors-safety song.</summary>
    void Gift()
    {
        var pos = B;
        switch (Rand(1, 3))
        {
            case 1:
                Facility.SpawnItem("Cupcake", "cupcake066", pos.X, pos.Y + 0.3f, pos.Z);
                ScpcbD.Core.Messages.Show("A cupcake with blue icing rolls out from between the strands. \"For Eric.\"", 70 * 5);
                break;
            case 2:
                Kitten066.Spawn(GetParent(), GlobalPosition + Vector3.Up * 0.2f, Player);
                ScpcbD.Core.Messages.Show("A grey kitten tumbles out of the strands, shakes itself and trots after you.", 70 * 5);
                break;
            default:
                Sfx.Play3D(this, "SFX\\SCP\\066\\Notes1.ogg", 8);
                ScpcbD.Core.Messages.Show("It plucks a tune on its strands and sings, high and wobbly: \"Never run with scissors, Eric, always point them down...\"", 70 * 7);
                break;
        }
    }

    /// <summary>The lie seen through: the Ninth and the slam together.</summary>
    void Worst()
    {
        if (Sfx.Play3D(this, "SFX\\SCP\\066\\Beethoven.ogg", 20) is { } ninth && !Player.Deaf) ninth.Bus = "Music";
        if (!Player.EarsCovered) Player.Deaf = true;   // hands over the ears in time: spared
        Player.CameraShake = 10;
        Sfx.Play2D(this, "SFX\\General\\BodyFall.ogg");
        Player.HurtBy(DeathKind.Slash, GlobalPosition).Injuries += Rnd(0.3f, 0.6f);
    }

    void BreatheBehind()
    {
        var cam = Player.Camera; var back = cam.GlobalBasis.Z; back.Y = 0;
        var at = Player.GlobalPosition + back.Normalized() * 0.55f + Vector3.Up * 0.9f;
        var p = new AudioStreamPlayer3D { Stream = Sfx.Get($"SFX\\Character\\D9341\\breath{Rand(0, 4)}.ogg"), PitchScale = 0.62f, VolumeDb = 4, MaxDistance = 6 };
        GetParent().AddChild(p);
        p.GlobalPosition = at;
        p.Play();
        p.Finished += p.QueueFree;
    }

    /// <summary>The bee: out from the strands, a sting, and away.</summary>
    void Bee(float dist)
    {
        _bee = new Node3D();
        GetParent().AddChild(_bee);
        _bee.GlobalPosition = GlobalPosition + Vector3.Up * 0.4f;
        var body = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.012f, Height = 0.03f }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.7f, 0.1f) } };
        _bee.AddChild(body);
        _beeT = 70 * 4;
        var buzz = new AudioStreamPlayer3D { Stream = Sfx.Get(ScpcbD.Annex.AnnexMesh.AssetPath("buzz027.wav")), PitchScale = 1.8f, MaxDistance = 8 };
        _bee.AddChild(buzz); buzz.Play();
        if (dist < 4)
        {
            Player.HurtBy(DeathKind.Slash, GlobalPosition).Injuries += 0.08f;
            Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 70 * 6);
            ScpcbD.Core.Messages.Show("A bee crawls out of the strands and stings you on the neck. Your eyes swim.", 70 * 4);
        }
    }

    void TickBee()
    {
        if (_bee == null) return;
        _beeT -= 1;
        var away = (_bee.GlobalPosition - Player.GlobalPosition) with { Y = 0 };
        _bee.GlobalPosition += (away.Normalized() * 0.05f + new Vector3(Rnd(-0.02f, 0.02f), Rnd(-0.005f, 0.012f), Rnd(-0.02f, 0.02f)));
        if (_beeT <= 0) { _bee.QueueFree(); _bee = null; }
    }

    /// <summary>Right-click with nothing in hand on a calm SCP-066: pluck its strands (six notes). The opening of
    /// "Happy Birthday" - the torn log page gives it - always gets a cupcake.</summary>
    public static bool TryPluck(PlayerController pc)
    {
        if (Ui == null || Ui.DialogOpen) return false;
        var cam = pc.Camera;
        foreach (var n in pc.GetTree().GetNodesInGroup("npc066"))
        {
            if (n is not Npc066 e || !IsInstanceValid(e) || e.State > 1 || e._asking) continue;
            var d = e.GlobalPosition + Vector3.Up * 0.2f - cam.GlobalPosition;
            if (d.Length() > 2.4f || d.Normalized().Dot(-cam.GlobalBasis.Z) < 0.85f) continue;
            _plucked.Clear();
            e.PluckDialog();
            return true;
        }
        return false;
    }

    void PluckDialog()
    {
        string played = _plucked.Count == 0 ? "The strands hang loose and still, waiting." : "You've plucked: " + string.Join("-", _plucked);
        Ui!.ShowDialog("SCP-066", played, new[] { "Strand 1", "Strand 2", "Strand 3", "Strand 4", "Strand 5", "Strand 6", "Stop" }, i =>
        {
            if (i < 0 || i == 6) return;
            _plucked.Add(i + 1);
            Sfx.Play3D(this, $"SFX\\SCP\\066\\Notes{i + 1}.ogg", 8);
            if (_plucked.Count < 6) { PluckDialog(); return; }
            if (System.Linq.Enumerable.SequenceEqual(_plucked, HappyBirthday))
            {
                ScpcbD.Core.Messages.Show("\"...happy birthday to you!\" It shivers with joy and pushes out a cupcake for you.", 70 * 5);
                Facility.SpawnItem("Cupcake", "cupcake066", B.X, B.Y + 0.3f, B.Z);
                if (Mood == 1) Mood = 0;
            }
            else ScpcbD.Core.Messages.Show("It hums along tunelessly, then rolls a little way off.", 70 * 3);
        });
    }

    void Surprise(float dist)
    {
        if (Rand(1, 2) == 1) Sfx.Play3D(this, $"SFX\\SCP\\066\\Eric{Rand(1, 3)}.ogg", 8);
        else Sfx.Play3D(this, $"SFX\\SCP\\066\\Notes{Rand(1, 6)}.ogg", 8);
        if (Mood == 2)
        {
            // it believes you're Eric: no harm meant; now and then another gift
            if (Rand(1, 3) == 1) Gift();
            return;
        }
        switch (Rand(1, 7))
        {
            case 1:
                // Beethoven's Ninth, deafeningly
                // (CB deafens for 45 s, 60 on Keter; here it lasts until SCP-500 or SCP-427 cures it.)
                // The Ninth itself is heard over the silence it leaves.
                if (Sfx.Play3D(this, "SFX\\SCP\\066\\Beethoven.ogg", 20) is { } ninth && !Player.Deaf) ninth.Bus = "Music";
                if (!Player.EarsCovered) Player.Deaf = true;
                Player.CameraShake = 10;
                break;
            case 2: State3 = Rand(1400, 2800); break;   // longer than CB's (card 2026-12-14)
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
                    if (dist < 0.8f) Player.HurtBy(DeathKind.Slash, GlobalPosition).Injuries += Rnd(0.3f, 0.5f);
                }
                break;
            case 5: Bee(dist); break;
        }
    }
}
