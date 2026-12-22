using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// The intro (UpdateEvents Case "173", only when the map is made with the intro): waking up in the
/// cell, Ulgrin and his partner escorting you past the PA announcements and the other cells (refuse
/// and they gas the cell, run and they shoot), Ulgrin's "oh, and by the way" with the SCP-173
/// document, the test chamber with the two other Class-Ds, Franklin's orders over the intercom,
/// the blackout in which SCP-173 kills both Class-Ds and the guard on the balcony, and the vent
/// that drops you into the start room's chamber.
/// </summary>
public partial class EventSystem
{
    readonly NpcHuman?[] _in = new NpcHuman?[11];
    Node3D? _intro173b, _introLabels;
    AudioStreamPlayer? _paChannel, _franklin;
    AudioStreamPlayer3D? _ulgrinVoice, _partnerVoice, _musicGuard, _chamberHum, _scientistTalk;
    string _pa = "";
    bool _see173Played, _introDone;

    /// <summary>PositionEntity Collider with one coordinate changed: moves the body directly (no Teleport,
    /// which lifts the feet and resets the view).</summary>
    void ClampPlayer(float? x = null, float? z = null)
    {
        var g = Player.GlobalPosition;
        if (x is { } bx) g.X = bx * K;
        if (z is { } bz) g.Z = -bz * K;
        Player.GlobalPosition = g;
    }

    Vector3 IR(EventInstance e, float x, float y, float z) => new(e.Room.X + x * RS, y, e.Room.Z + z * RS);

    void BuildIntro(RoomInstance r)
    {
        var rb = new Vector3(r.X, r.Y, r.Z);
        _intro173b = SolidProp(@"GFX\map\173_2.b3d", rb, RS, r.Angle);
        _introLabels = MakeProp(@"GFX\map\intro_labels.b3d", rb, RS, 0, r.Angle)?.Holder;
        // the camera over the cell block, shown on the monitor by the observation window
        var sc = SecurityCam.Create(new Vector3(r.X - 4048 * RS, r.Y - 32 * RS, r.Z - 1232 * RS), r.Angle + 270, 20, 45);
        sc.Player = Player;
        sc.Close = () => PlayerRoom == r;
        AddChild(sc);
        float scale = RS * 4.5f * 0.4f;
        var probe = ModelBuilder.Instantiate(GamePaths.Resolve(@"GFX\map\monitor.b3d"));
        var mb = probe != null ? MeshBox(probe) : Vector3.One;
        probe?.QueueFree();
        sc.AddScreen(this, new Vector3(r.X - 2256 * RS, 224 * RS, r.Z - 928 * RS), r.Angle + 90, new Vector2(mb.X, mb.Y) * scale * 0.95f * K, scale);
    }

    /// <summary>The start room's office: the camera over SCP-173's chamber and its monitor.</summary>
    void BuildStartCamera(RoomInstance r)
    {
        Vector3 At(float x, float y, float z)
        {
            var l = MapGenerator.RotY(new System.Numerics.Vector3(x, y, z) * RS, r.Angle);
            return new Vector3(r.X + l.X, r.Y + l.Y, r.Z + l.Z);
        }
        var sc = SecurityCam.Create(At(-336, 352, 48), r.Angle + 270, 20, 45);
        sc.Player = Player;
        sc.Close = () => PlayerRoom == r;
        AddChild(sc);
        float scale = RS * 4.5f * 0.4f;
        var probe = ModelBuilder.Instantiate(GamePaths.Resolve(@"GFX\map\monitor.b3d"));
        var mb = probe != null ? MeshBox(probe) : Vector3.One;
        probe?.QueueFree();
        sc.AddScreen(this, At(1456, 608, 352), r.Angle + 90, new Vector2(mb.X, mb.Y) * scale * 0.95f * K, scale);
    }

    void Say(ref AudioStreamPlayer3D? ch, Node3D at, string file, float range = 10)
    {
        if (ch != null && IsInstanceValid(ch)) ch.Stop();
        ch = Sfx.Play3D(at, file, range);
    }
    static bool Playing(Node? ch) => ch switch { AudioStreamPlayer3D p => IsInstanceValid(p) && p.Playing, AudioStreamPlayer p => IsInstanceValid(p) && p.Playing, _ => false };

    bool Intro173(EventInstance e)
    {
        var r = e.Room;
        if (_introDone) return true;
        if (PlayerRoom != r && e.State != 0) return true;
        if (PlayerRoom == r)
        {
            // CameraFogMode 0, AmbientLight 140, range 15 (40 before the cell)
            if (Atmosphere != null) Atmosphere.Outdoor = (1000, 1000, Colors.Black, Color.Color8(140, 140, 140), e.State >= 10 ? 15 : 40);
            if (e.State >= 10 && _in[7] != null) { _in[7]!.QueueFree(); _in[7] = null; }
        }
        if (Player.KillTimer < 0 || e.State2 != 0)
        {
            if (Player.KillTimer < 0 && _in[3]?.State == 1) Sfx.Play2D(this, @"SFX\Room\Intro\Guard\Ulgrin\EscortTerminated.ogg");
            e.State2 = 1;
            // co-op: the host died in the intro - it's over for everyone (the others to SCP-173's chamber)
            if (Players.Multi && !_introDone)
            {
                IntroCoopOver(r); _introDone = true; GD.Print("[intro] nobody's left alive in it: the intro is over");
                // the intro's light off again, as its own ending does (user 2026-12-21: no fog for anyone after the host died)
                if (Atmosphere != null) Atmosphere.Outdoor = null;
                GD.Print("[intro] the facility's fog again (host)");
            }
            return false;
        }

        IntroCoopTick(e);   // co-op: the others' cells, and the escort's leash (EventSystem.IntroCoop)
        if (e.State3 > 0) { Escort(e); return false; }
        Chamber(e);
        return false;
    }

    // ---------------------------------------------------------------- the cell block and the escort

    /// <summary>Co-op: the player the escort answers to - the living one nearest the guard.</summary>
    PlayerController EscortPlayer(NpcHuman guard)
    {
        PlayerController best = Player; float bd = float.MaxValue;
        foreach (var p in Players.All.Count > 0 ? Players.All : new System.Collections.Generic.List<PlayerController> { Player })
            if (IsInstanceValid(p) && p.KillTimer >= 0 && Flat(B(p.GlobalPosition), guard.B) is var d && d < bd) { bd = d; best = p; }
        return best;
    }

    void Escort(EventInstance e)
    {
        var r = e.Room;
        if (Audio != null) Audio.EventMusic = 13;
        if (_in[3] is { } u) Player.CurrSpeed = Mathf.Min(Player.CurrSpeed - Player.CurrSpeed * (0.008f / Mathf.Max(u.B.DistanceTo(PC), 0.01f)), Player.CurrSpeed);
        if (e.State3 < 170)
        {
            if (e.State3 == 1) WakeStart();
            if (e.State3 < 3) e.State3 += 1f / 100f;
            else if (e.State3 < 15 || e.State3 >= 50) e.State3 += 1f / 30f;
            if (e.State3 < 15)
            {
                // waking up: CB's, lying on the bed, sitting up, getting up, turning to the door (EventSystem.IntroCoop)
                if (!WakePose(e.State3, r, 0))
                {
                    e.State3 = 15;
                    Messages.Show("Pick up the paper on the desk.", 70 * 7);
                }
            }
            // co-op: any player picking up their leaflet (and reading it) brings the guards, not only the host (user
            // 2026-12-21)
            var everyone = Players.Multi ? Players.All.Where(p => Players.Usable(p, true)).ToList() : new System.Collections.Generic.List<PlayerController> { Player };
            if (e.State3 >= 15 && e.State3 < 40)
            {
                foreach (var p in everyone)
                    if (p.Inv?.Slots[0] != null || (p == Player && Inventory?.Slots[0] != null))
                    {
                        using (Players.FocusOn(p)) Messages.Show("Press TAB to open the inventory.", 70 * 7);
                        if (Players.Multi) GD.Print($"[intro] player {p.Slot} picked up their leaflet: the guards are coming");
                        e.State3 = 40;
                        return;
                    }
            }
            if (everyone.Any(p => (p == Player ? Inventory : p.Inv)?.SelectedItem != null)) e.State3 += 1f / 5f;
            return;
        }
        var ulgrin = _in[3]!; var partner = _in[4]!; var musicGuard = _in[5];
        if (e.State3 < 700)
        {
            if (ulgrin.State == 7)
            {
                if (e.Str != "door") { Say(ref _ulgrinVoice, ulgrin, @"SFX\Room\Intro\Guard\Ulgrin\BeforeDoorOpen.ogg"); e.Str = "door"; }
                if (!Playing(_ulgrinVoice) && IntroCellsMayOpen())   // co-op: not till everyone has loaded in
                {
                    Say(ref _ulgrinVoice, ulgrin, @"SFX\Room\Intro\Guard\Ulgrin\ExitCell.ogg");
                    ulgrin.State = 9; partner.State = 9; if (musicGuard != null) musicGuard.State = 9;
                    OpenLocked(r, 6);
                    IntroCellsOpen(r);   // co-op: the other players' cells too
                }
            }
            else
            {
                e.Str = "";
                e.State3 = Mathf.Min(e.State3 + 1f / 4f, 699);
                if (OutOfCell(r, Player))   // the player the intro's about: co-op, whoever stepped out first (IntroLeader)
                {
                    if (e.State3 > 250)
                    {
                        Say(ref _ulgrinVoice, ulgrin, $"SFX\\Room\\Intro\\Guard\\Ulgrin\\Escort{Rand(1, 2)}.ogg");
                        var to = new Vector3(r.X - 320 * RS, 0.3f, r.Z - 704 * RS);
                        ulgrin.FindPath(to); partner.FindPath(to);
                        e.State3 = 710;
                    }
                }
                else
                {
                    // still in the cell
                    ulgrin.State = 9;
                    float before = e.State3 - 1f / 4f;
                    if (before < 350 && e.State3 >= 350) Say(ref _ulgrinVoice, ulgrin, $"SFX\\Room\\Intro\\Guard\\Ulgrin\\ExitCellRefuse{Rand(1, 2)}.ogg");
                    else if (before < 550 && e.State3 >= 550) Say(ref _ulgrinVoice, ulgrin, $"SFX\\Room\\Intro\\Guard\\Ulgrin\\CellGas{Rand(1, 2)}.ogg");
                    else if (e.State3 > 630)
                    {
                        if (PC.Z > r.Z + 490 * RS) ClampPlayer(z: r.Z + 490 * RS);
                        if (Facility.DoorFor(r.RoomDoors[6]) is { Open: true })
                        {
                            OpenLocked(r, 6);
                            for (int i = 0; i <= 1; i++)
                                Smoke.Emit(this, new Vector3(r.X - (2976 + 192 * i + 1024) * RS, 373 * RS, r.Z + 204 * RS), new Vector3(0, -1, 0), 0.03f, 0.003f, 7);
                        }
                        Player.EyeIrritation = Mathf.Max(Player.EyeIrritation + 4, 1);
                    }
                }
            }
        }
        else if (e.State3 < 800)
        {
            e.State3 += 1f / 4f;
            MusicGuardNotices(ulgrin, partner, musicGuard);
        }
        else if (e.State3 < 900) Corridor(e, ulgrin, partner, musicGuard);
        else if (e.State3 <= 905) OhByTheWay(e, ulgrin);
        else
        {
            if (ulgrin.Frame <= 620.5f && ulgrin.State == 8) ulgrin.Animate(608, 621, 0.4f, false);
            else
            {
                ulgrin.Angle = ulgrin.Yaw;
                ulgrin.State = 9; partner.State = 9;
                if (new Vector2(PC.X - r.X, PC.Z - r.Z).Length() < 4)
                {
                    OpenLocked(r, 2);
                    e.State3 = 0;
                    ulgrin.State = 0; partner.State = 0;
                    Facility.DoorFor(r.RoomDoors[1])?.Use(null, false);
                }
            }
        }
        if (_in[7] is { } talker)
        {
            talker.Yaw = 180 + Mathf.Sin(Mathf.DegToRad(Time.GetTicksMsec() / 20f)) * 3;
            talker.PlaceAt(new Vector3(r.X - 3361 * RS, -315 * RS, r.Z - 2165 * RS));
            talker.State = 6; talker.SetFrame(182);
            talker.Gravity = false; talker.CollisionMask = 0; talker.CollisionLayer = 0;
            if (_in[6]?.State == 1) LoopAt(ref _scientistTalk, talker, @"SFX\Room\Intro\Scientist\Conversation.ogg", 7, 1);
        }
    }

    /// <summary>The guard with the music by the far cells notices you slipping away.</summary>
    void MusicGuardNotices(NpcHuman ulgrin, NpcHuman partner, NpcHuman? mg)
    {
        if (mg == null || mg.State == 11) return;
        if (ulgrin.B.DistanceTo(mg.B) > 5 && partner.B.DistanceTo(mg.B) > 0 && mg.B.DistanceTo(PC) < 3.5f)
        {
            mg.State = 11; mg.State3 = 1; mg.Reload = 70 * 3;
            Sfx.Play3D(mg, @"SFX\Room\Intro\Guard\PlayerEscape.ogg", 10);
        }
    }

    void OpenLocked(RoomInstance r, int i)
    {
        if (Facility.DoorFor(r.RoomDoors[i]) is not { } d) return;
        d.Locked = false; d.Use(null, false); d.Locked = true;
    }

    /// <summary>The PA's random announcement, built like CB's EventStr chain.</summary>
    string MakeAnnouncement()
    {
        if (Rand(3) == 1) return $"scripted\\scripted{Rand(1, 5)}.ogg|off.ogg|";
        string s = $"1\\attention{Rand(1, 2)}.ogg";
        string who = Rand(3) switch { 1 => "crew", 2 => "scientist", _ => "security" };
        s += who switch { "crew" => $"|2\\crew{Rand(0, 5)}.ogg", "scientist" => $"|2\\scientist{Rand(0, 19)}.ogg", _ => $"|2\\security{Rand(0, 5)}.ogg" };
        if (Rand(2) == 1 && who == "scientist")
        {
            s += $"|3\\callonline.ogg|numbers\\{Rand(1, 9)}.ogg";
            if (Rand(2) == 1) s += $"|numbers\\{Rand(1, 9)}.ogg";
        }
        else
        {
            s += $"|3\\report{Rand(0, 1)}.ogg";
            s += who switch
            {
                "crew" => $"|4\\crew{Rand(0, 6)}.ogg" + (Rand(2) == 1 ? $"|5\\crew{Rand(0, 6)}.ogg" : ""),
                "scientist" => $"|4\\scientist{Rand(0, 7)}.ogg" + (Rand(2) == 1 ? "|5\\scientist0.ogg" : ""),
                _ => $"|4\\security{Rand(0, 5)}.ogg" + (Rand(2) == 1 ? $"|5\\security{Rand(1, 2)}.ogg" : ""),
            };
        }
        return s + "|off.ogg|";
    }

    void Corridor(EventInstance e, NpcHuman ulgrin, NpcHuman partner, NpcHuman? mg)
    {
        var r = e.Room;
        partner.Angle = 0;
        if (PC.X < r.X - 5376 * RS && _pa == "") _pa = MakeAnnouncement();
        // the scientist behind the window
        if (_in[6] is { } sci && Facility.DoorFor(r.RoomDoors[7]) is { } d7)
        {
            if (sci.State == 0)
            {
                if (d7.Open && new Vector2(PC.X - (r.X - 3328 * RS), PC.Z - (r.Z - 1232 * RS)).Length() < 5)
                {
                    sci.State = 1;
                    if (_pa == "done") Sfx.Play2D(this, $"SFX\\Room\\Intro\\PA\\scripted\\announcement{Rand(1, 7)}.ogg");
                }
            }
            else if (sci.B.Z > r.Z - 64 * RS)
            {
                sci.Yaw = CurveAngle(90, sci.Yaw, 15);
                if (d7.Open) d7.Use(null, false);
                if (d7.OpenState < 1) sci.State = 0;
            }
        }
        // the two guards and the Class-D on the catwalk
        if (_in[8] is { } g8 && _in[9] is { } d9 && _in[10] is { } g10)
        {
            if (g8.State == 7)
            {
                if (new Vector2(PC.X - (r.X - 6688 * RS), PC.Z - (r.Z - 1252 * RS)).Length() < 2.5f) { g8.State = 10; d9.State = 1; g10.State = 10; }
            }
            else if (g8.B.X < r.X - 7100 * RS) { g8.State = 0; d9.State = 0; g10.State = 0; }
        }
        if (mg != null) LoopAt(ref _musicGuard, mg, $"SFX\\Room\\Intro\\Guard\\Music{1 + (mg.GetInstanceId() % 5)}.ogg", 2, 0.5f);
        // the PA, one clip after another
        if (_pa != "" && _pa != "done")
        {
            if (_paChannel == null) _paChannel = Sfx.Play2D(this, @"SFX\Room\Intro\PA\on.ogg");
            if (!Playing(_paChannel))
            {
                int bar = _pa.IndexOf('|');
                string clip = _pa[..bar];
                _paChannel = Sfx.Play2D(this, "SFX\\Room\\Intro\\PA\\" + clip);
                _pa = _pa[(bar + 1)..];
                if (_pa == "")
                {
                    int t = Rand(1, 5);
                    Say(ref _ulgrinVoice, ulgrin, $"SFX\\Room\\Intro\\Guard\\Conversation{t}a.ogg");
                    Say(ref _partnerVoice, partner, $"SFX\\Room\\Intro\\Guard\\Conversation{t}b.ogg");
                    _pa = "done";
                }
            }
        }
        // the escort goes at the pace of whoever is with it (user 2026-12-21: it only moved when the host moved with it):
        // the living player nearest Ulgrin - the host alone, as in CB, when there's nobody else
        var esc = EscortPlayer(ulgrin);
        var ePB = B(esc.GlobalPosition); var ePC = ePB + new Vector3(0, 0.3f, 0);
        float dist = new Vector2(ePC.X - ulgrin.B.X, ePC.Z - ulgrin.B.Z).Length();
        if (dist < 3) ulgrin.State3 = Mathf.Min(Mathf.Max(ulgrin.State3 - 1, 0), 50);
        else
        {
            ulgrin.State3 = Mathf.Max(ulgrin.State3 + 1, 50);
            if (ulgrin.State3 >= 70 * 8 && ulgrin.State3 - 1 < 70 * 8 && ulgrin.State == 7)
            {
                // "keep up" ... "I'm not going to tell you again" ... then they shoot
                _partnerVoice?.Stop();
                if (ulgrin.State2 < 2) { Say(ref _ulgrinVoice, ulgrin, $"SFX\\Room\\Intro\\Guard\\Ulgrin\\EscortRefuse{Rand(1, 2)}.ogg"); ulgrin.State3 = 50; ulgrin.State2 = 3; }
                else if (ulgrin.State2 == 3) { Say(ref _ulgrinVoice, ulgrin, $"SFX\\Room\\Intro\\Guard\\Ulgrin\\EscortPissedOff{Rand(1, 2)}.ogg"); ulgrin.State3 = 50; ulgrin.State2 = 4; }
                else if (ulgrin.State2 == 4) { Say(ref _ulgrinVoice, ulgrin, $"SFX\\Room\\Intro\\Guard\\Ulgrin\\EscortKill{Rand(1, 2)}.ogg"); ulgrin.State3 = 50 + 70 * 2.5f; ulgrin.State2 = 5; }
                else if (ulgrin.State2 == 5)
                {
                    foreach (var g in new[] { ulgrin, partner, mg }) if (g != null) { g.State = 11; g.State3 = 1; }
                }
            }
            MusicGuardNotices(ulgrin, partner, mg);
        }
        if (ulgrin.State != 11)
        {
            if (dist < Mathf.Clamp(4 - ulgrin.State3 * 0.05f, 1.5f, 4))
            {
                if (ulgrin.PathStatus != 1)
                {
                    ulgrin.State = 7;
                    ulgrin.Yaw = Units.CurveValue(YawTo(ulgrin.B, ePB), ulgrin.Yaw, 20);
                    if (ulgrin.PathStatus == 2)
                    {
                        var to = new Vector3(r.X - 320 * RS, 0.3f, r.Z - 704 * RS);
                        ulgrin.FindPath(to); partner.FindPath(to);
                        ulgrin.State = 3;
                    }
                }
                else ulgrin.State = 3;
            }
            else
            {
                ulgrin.State = 7;
                ulgrin.Yaw = Units.CurveValue(YawTo(ulgrin.B, ePB), ulgrin.Yaw, 20);
                if (dist > 5.5f)
                {
                    // you ran: he comes after you
                    ulgrin.PathStatus = 2;
                    if (ulgrin.State2 == 0)
                    {
                        Say(ref _ulgrinVoice, ulgrin, @"SFX\Room\Intro\Guard\Ulgrin\EscortRun.ogg");
                        ulgrin.State2 = 1;
                    }
                    ulgrin.State = 5;
                    ulgrin.EnemyX = ePC.X; ulgrin.EnemyZ = ePC.Z;
                }
            }
            float d2 = ePC.DistanceTo(partner.B);
            if (d2 > 1.5f && ulgrin.B.DistanceTo(ePC) < ulgrin.B.DistanceTo(partner.B)) partner.State = 3;
            else { partner.State = 5; partner.EnemyX = ePC.X; partner.EnemyZ = ePC.Z; }
        }
        // at the test chamber's door
        var door2 = Facility.DoorFor(r.RoomDoors[2]);
        if (door2 != null)
        {
            var db = B(door2.GlobalPosition);
            if (new Vector2(ulgrin.B.X - db.X, ulgrin.B.Z - db.Z).Length() < 4.5f && new Vector2(ePC.X - db.X, ePC.Z - db.Z).Length() < 5)
            {
                var o0 = Obj(e, 0); var o1 = Obj(e, 1); var o2 = Obj(e, 2); var o5 = Obj(e, 5);
                _in[0] = SpawnHuman(NpcHuman.Kind.Guard, o0); _in[0]!.Angle = 180;
                _in[1] = SpawnHuman(NpcHuman.Kind.ClassD, new Vector3(o1.X, 0.5f, o1.Z)); _in[1]!.Yaw = YawTo(o1, o5);
                _in[2] = SpawnHuman(NpcHuman.Kind.ClassD, new Vector3(o2.X, 0.5f, o2.Z)); _in[2]!.Yaw = YawTo(o2, o5);
                _in[2]!.ChangeTexture(6);
                ulgrin.State = 9;
                _scientistTalk?.Stop();
                _intro173b?.QueueFree(); _intro173b = null;
                _introLabels?.QueueFree(); _introLabels = null;
                if (mg != null) { mg.QueueFree(); _in[5] = null; _musicGuard?.Stop(); }
                for (int i = 8; i <= 10; i++) { _in[i]?.QueueFree(); _in[i] = null; }
                Say(ref _ulgrinVoice, ulgrin, $"SFX\\Room\\Intro\\Guard\\Ulgrin\\EscortDone{Rand(1, 5)}.ogg");
                if (_in[6] is { } sci2)
                {
                    // CB drops him from here onto the floor by the window; he's posed by the script from
                    // now on, so stand him on the floor and keep the desk from shoving him every tick
                    var at = new Vector3(r.X - 1190 * RS, 450 * RS, r.Z + 456 * RS);
                    var down = GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(Units.FromBlitz(at.X, at.Y, at.Z), Units.FromBlitz(at.X, at.Y - 3, at.Z), 1));
                    if (down.Count > 0) at.Y = ((Vector3)down["position"]).Y / K + 0.32f;
                    sci2.PlaceAt(at);
                    sci2.Gravity = false; sci2.CollisionMask = 0; sci2.CollisionLayer = 0;
                    sci2.Yaw = YawTo(sci2.B, new Vector3(r.X, 0, r.Z));
                    sci2.CurrSpeed = 0; sci2.State = 0;
                }
                e.State3 = 905;
                IntroGatherAtDoor(e, esc);   // co-op: the others with the guards come up too, before the door shuts behind
                OpenLocked(r, 3);
                partner.State = 9;
            }
        }
    }

    public static bool ForceIntroClick;
    public NpcHuman? IntroGuard => _in[3];
    public NpcHuman? IntroPartner => _in[4];

    /// <summary>Ulgrin: "Oh, and by the way..." and the SCP-173 document.</summary>
    void OhByTheWay(EventInstance e, NpcHuman ulgrin)
    {
        if (!Playing(_ulgrinVoice) && ulgrin.Frame < 358)
        {
            ulgrin.State = 8;
            Say(ref _ulgrinVoice, ulgrin, @"SFX\Room\Intro\Guard\Ulgrin\OhAndByTheWay.ogg");
            ulgrin.SetFrame(358);
        }
        else if (ulgrin.Frame >= 358)
        {
            ulgrin.Yaw = YawTo(ulgrin.B, B(EscortPlayer(ulgrin).GlobalPosition));   // to whoever's nearest him
            if (ulgrin.Frame <= 481.5f) ulgrin.Animate(358, 482, 0.4f, false);
            else
            {
                ulgrin.Animate(483, 607, 0.2f);
                // co-op: any player beside him can take it (user 2026-12-21: only the host could, and the host had been
                // left behind the door - a softlock); whoever does is the one the intro goes on with
                foreach (var p in Players.All.Count > 0 ? Players.All.ToList() : new System.Collections.Generic.List<PlayerController> { Player })
                {
                    if (!Players.Usable(p, true)) continue;
                    if (ForceIntroClick && p != EscortPlayer(ulgrin)) continue;   // (test: the click comes from the one beside him)
                    using var __f = Players.FocusOn(p);
                    if (!(ulgrin.B.DistanceTo(PC) < 1.5f && InView(ulgrin.GlobalPosition + new Vector3(0, 0.5f * K, 0)) || ForceIntroClick)) continue;
                    if (Interaction != null) Interaction.EventHand = ulgrin;
                    if (!ClickedThisTick() && !ForceIntroClick) continue;
                    ForceIntroClick = false;
                    var doc = Facility.SpawnItem("Document SCP-173", "paper", PC.X, PC.Y, PC.Z);
                    Inventory?.PickItem(doc);
                    OpenLocked(e.Room, 2);
                    e.State3 = 910;
                    ulgrin.SetFrame(608);
                    if (Players.Multi) { _eventOwner[e] = p; GD.Print($"[intro] player {p.Slot} took the SCP-173 document"); }
                    break;
                }
            }
        }
    }

    // ---------------------------------------------------------------- the test chamber

    void Chamber(EventInstance e)
    {
        var r = e.Room;
        if (e.State == 0)
        {
            if (PlayerRoom != r) return;
            if (Scp173 != null) Scp173.Idle = 1;
            _in[3] = SpawnHuman(NpcHuman.Kind.Guard, new Vector3(r.X - 4096 * RS + Rnd(-0.3f, 0.3f), 0.3f, r.Z + Rand(860, 896) * RS));
            _in[3]!.Yaw = r.Angle + 180; _in[3]!.State = 7;
            _in[4] = SpawnHuman(NpcHuman.Kind.Guard, new Vector3(r.X - 3840 * RS, 0.3f, r.Z + 768 * RS));
            _in[4]!.Yaw = r.Angle + 135; _in[4]!.State = 7;
            _in[5] = SpawnHuman(NpcHuman.Kind.Guard, new Vector3(r.X - 8288 * RS, 0.3f, r.Z + 1096 * RS));
            _in[5]!.Yaw = r.Angle + 180; _in[5]!.State = 7;
            _in[6] = SpawnHuman(NpcHuman.Kind.ClassD, new Vector3(r.X - 3712 * RS, -0.3f, r.Z - 2208 * RS));
            _in[6]!.ChangeTexture(3);
            _in[7] = SpawnHuman(NpcHuman.Kind.ClassD, new Vector3(r.X - 3712 * RS, -0.3f, r.Z - 2208 * RS));
            _in[7]!.ChangeTexture(2);
            _in[8] = SpawnHuman(NpcHuman.Kind.Guard, new Vector3(r.X - 3800 * RS, 1.0f, r.Z - 3900 * RS)); _in[8]!.State = 7;
            _in[9] = SpawnHuman(NpcHuman.Kind.ClassD, new Vector3(r.X - 4000 * RS, 1.1f, r.Z - 3900 * RS)); _in[9]!.State2 = 1;
            _in[10] = SpawnHuman(NpcHuman.Kind.Guard, new Vector3(r.X - 4200 * RS, 1.0f, r.Z - 3900 * RS)); _in[10]!.State = 7;
            for (int i = 8; i <= 10; i++) _in[i]!.Yaw = 90;
            var o5 = Obj(e, 5);
            Scp173?.PlaceAt(new Vector3(o5.X, 0.5f, o5.Z));
            PutPlayer(r.X - (3072 + 1024) * RS, 0.3f, r.Z + 192 * RS);
            e.State = 1;
            e.State3 = 1;
            return;
        }
        LoopAt(ref _chamberHum, Anchor(e, 4), @"SFX\Room\Intro\173Chamber.ogg", 6, 1);
        var sci = _in[6]!; var d1 = _in[1]; var d2 = _in[2]; var balcony = _in[0];
        var s173 = Scp173;
        if (e.State < 10000)
        {
            if (Playing(_franklin))
            {
                sci.State = 6;
                if (sci.Frame >= 325) sci.Animate(326, 328, 0.02f, false); else sci.Animate(320, 328, 0.05f, false);
            }
            else sci.Animate(328, 320, -0.02f, false);
            if (!_see173Played && s173 != null && InView(s173.GlobalPosition) && Visible173())
            {
                Messages.Show("Press SPACE to blink.", 70 * 4);
                Sfx.Play2D(this, @"SFX\Room\Intro\See173.ogg");
                _see173Played = true;
            }
            float before = e.State;
            e.State = Mathf.Min(e.State + 1f / 3f, 5000);
            bool Crossed(float t) => e.State >= t && before < t;
            if (Crossed(130)) _franklin = Sfx.Play2D(this, @"SFX\Room\Intro\Scientist\Franklin\EnterChamber.ogg");
            else if (e.State > 230 && d1 != null && d2 != null)
            {
                bool inPlace = true;
                for (int i = 1; i <= 2; i++)
                {
                    var n = _in[i]!; var target = Obj(e, i + 2);
                    if (new Vector2(n.B.X - target.X, n.B.Z - target.Z).Length() > 0.3f)
                    {
                        n.Yaw = Units.CurveValue(YawTo(n.B, target), n.Yaw, 15);
                        if (e.State > 200 + i * 30) n.State = 1;
                        inPlace = false;
                    }
                    else { n.State = 0; n.Yaw = Units.CurveValue(YawTo(n.B, Obj(e, 5)), n.Yaw, 15); }
                }
                if (PC.X < r.X + 408 * RS)
                {
                    if (Crossed(450)) _franklin = Sfx.Play2D(this, @"SFX\Room\Intro\Scientist\Franklin\Refuse1.ogg");
                    else if (Crossed(650)) _franklin = Sfx.Play2D(this, @"SFX\Room\Intro\Scientist\Franklin\Refuse2.ogg");
                    else if (Crossed(850))
                    {
                        Facility.DoorFor(r.RoomDoors[1])?.Use(null, false);
                        _franklin = Sfx.Play2D(this, @"SFX\Room\Intro\Scientist\Franklin\Refuse3.ogg");
                    }
                    else if (e.State > 1000 && balcony != null)
                    {
                        // you wouldn't go in: fire at will
                        balcony.State = 1; balcony.State2 = 10; balcony.State3 = 1;
                        if (_in[3] != null) _in[3]!.State = 11;
                        OpenLocked(r, 2);
                        e.State2 = 1;
                        return;
                    }
                    if (e.State > 850 && PC.X > r.X + 352 * RS) ClampPlayer(x: r.X + 352 * RS);
                }
                else if (inPlace)
                {
                    e.State = 10000;
                    Facility.DoorFor(r.RoomDoors[1])?.Use(null, false);
                }
            }
            sci.State = 7;
            sci.Yaw = Units.CurveValue(YawTo(sci.B, PB), sci.Yaw, 20);
            if (s173 != null) { var o5 = Obj(e, 5); s173.PlaceAt(new Vector3(o5.X, B(s173.GlobalPosition).Y, o5.Z)); }
        }
        else if (e.State < 14000)
        {
            // in the chamber with SCP-173
            float before = e.State;
            e.State = Mathf.Min(e.State + 1, 13000);
            bool Crossed(float t) => e.State >= t && before < t;
            if (e.State < 10300 && PC.X < r.X + 352 * RS) ClampPlayer(x: r.X + 352 * RS);
            sci.State = 6;
            if (s173 != null) sci.Yaw = Units.CurveValue(YawTo(sci.B, B(s173.GlobalPosition)), sci.Yaw, 50);
            if (Crossed(10300))
            {
                _franklin = Sfx.Play2D(this, @"SFX\Room\Intro\Scientist\Franklin\Approach173.ogg");
                if (PC.X < r.X + 352 * RS) ClampPlayer(x: r.X + 352 * RS);
            }
            else if (Crossed(10440)) { Facility.DoorFor(r.RoomDoors[1])?.Use(null, false); Sfx.Play2D(this, @"SFX\Room\Intro\Bang1.ogg"); }
            else if (Crossed(10740)) _franklin = Sfx.Play2D(this, @"SFX\Room\Intro\Scientist\Franklin\Problem.ogg");
            else if (Crossed(11145))
            {
                Sfx.Play2D(this, @"SFX\Room\Intro\Light1.ogg");
                if (d2 != null) Sfx.Play3D(d2, @"SFX\Room\Intro\ClassD\DontLikeThis.ogg");
            }
            else if (Crossed(11561))
            {
                // the lights go out
                e.State = 14000;
                Sfx.Play2D(this, @"SFX\Room\Intro\Horror.ogg");
                if (d1 != null) Sfx.Play3D(d1, @"SFX\Room\Intro\ClassD\Breen.ogg");
            }
            if (e.State >= 10440 && e.State < 11561 && balcony != null && Facility.DoorFor(r.RoomDoors[1]) is { } dd1 && PC.X < B(dd1.GlobalPosition).X && balcony.State != 12)
            {
                Sfx.Play3D(balcony, $"SFX\\Room\\Intro\\Guard\\Balcony\\Alert{Rand(1, 2)}.ogg", 20);
                balcony.State = 12; balcony.State2 = 1;
            }
            if (e.State > 10300)
            {
                if (e.State > 10560 && d1 != null)
                {
                    if (e.State < 10750) { d1.State = 1; d1.CurrSpeed = 0.005f; }
                    else { d1.State = 0; d1.CurrSpeed = Units.CurveValue(0, d1.CurrSpeed, 10); }
                }
                if (sci.Frame >= 325) sci.Animate(326, 328, 0.02f, false); else sci.Animate(320, 328, 0.05f, false);
            }
            if (s173 != null) { var o5 = Obj(e, 5); s173.PlaceAt(new Vector3(o5.X, B(s173.GlobalPosition).Y, o5.Z)); }
        }
        else if (e.State < 20000) { Blackout(e, sci, d1!, d2!, balcony!); if (e.State >= 14065) _173DragSnd?.Stop(); }
        else if (e.State < 30000) Vent(e, balcony!);
    }

    bool Visible173()
    {
        if (Scp173 == null) return false;
        var q = ScpcbD.Core.Ray.Q(Player.Camera.GlobalPosition, Scp173.GlobalPosition + new Vector3(0, 0.5f * K, 0), 1 | DoorNode.DoorLayer, new Godot.Collections.Array<Rid> { Player.GetRid() });
        return GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    float _173Drag;
    AudioStreamPlayer3D? _173DragSnd;

    /// <summary>The blackout: SCP-173 snaps the first Class-D's neck, then the other's.</summary>
    void Blackout(EventInstance e, NpcHuman sci, NpcHuman d1, NpcHuman d2, NpcHuman balcony)
    {
        var s173 = Scp173!;
        var s = B(s173.GlobalPosition);
        // your eyes are drawn to it
        Player.YawDeg = CurveAngle(YawTo(B(Player.Camera.GlobalPosition), s), Player.YawDeg, 40);
        sci.State = 6;
        sci.Yaw = Units.CurveValue(YawTo(sci.B, s), sci.Yaw, 20);
        sci.Animate(357, 381, 0.05f);
        float before = e.State;
        e.State = Mathf.Min(e.State + 1, 19000);
        if (e.State < 14100)
        {
            if (e.State < 14060)
            {
                Player.BlinkTimer = Mathf.Max((14000 - e.State) / 2 - Rnd(0, 1), -10);
                if (Player.BlinkTimer == -10)
                {
                    var to = d1.B - s; to.Y = 0;
                    if (to.Length() > 0.01f) s173.PlaceAt(s + to.Normalized() * s173.Speed * 0.6f);
                    _173Drag = Units.CurveValue(1, _173Drag, 3);
                    LoopAt(ref _173DragSnd, s173, @"SFX\SCP\173\StoneDrag.ogg", 10, _173Drag);
                }
                else _173Drag = Mathf.Max(0, _173Drag - 1f / 20);
            }
            else if (e.State < 14065)
            {
                _173DragSnd?.Stop();
                Player.BlinkTimer = -10;
                if (d1.State == 0) Sfx.Play3D(s173, $"SFX\\SCP\\173\\NeckSnap{Rand(1, 3)}.ogg");
                d1.SetFrame(0); d1.State = 6;
                s173.PlaceAt(new Vector3(d1.B.X, s.Y, d1.B.Z));
                d2.State = 3;
                d2.Animate(406, 382, -0.01f * 15);
                d2.ExtraMove = -0.01f;
                balcony.State = 12;
                balcony.Angle = 180;
                Sfx.Play3D(balcony, $"SFX\\Room\\Intro\\Guard\\Balcony\\WTF{Rand(1, 2)}.ogg", 20);
                balcony.State2 = 0;
            }
            else
            {
                d1.Animate(0, 19, 0.2f, false);
                if (e.Str != "gasp") { Sfx.Play3D(d2, @"SFX\Room\Intro\ClassD\Gasp.ogg", 8); e.Str = "gasp"; }
            }
            if (e.State > 14080 && before < 14080) Sfx.Play2D(this, @"SFX\Room\Intro\Light3.ogg");
            Player.CameraShake = 3;
        }
        else if (e.State < 14200)
        {
            d1.Animate(0, 19, 0.2f, false);
            balcony.State = 8;
            if (e.State > 14105)
            {
                if (d2.State != 6) Sfx.Play3D(d2, @"SFX\SCP\173\NeckSnap2.ogg", 8);
                d2.State = 6;
                s173.PlaceAt(new Vector3(d2.B.X, s.Y, d2.B.Z));
            }
            if (e.State < 14130) { d2.SetFrame(50); Player.BlinkTimer = -10; Player.LightBlink = 1; }
            else { d2.Animate(50, 60, 0.2f, false); s173.Idle = 0; }
            if (e.State > 14100 && before < 14100) Sfx.Play2D(this, @"SFX\Room\Intro\Bang2.ogg");
            if (e.State < 14150) Player.CameraShake = 5;
        }
        else
        {
            d2.Animate(45, 60, 0.2f, false);
            if (e.State > 14300)
            {
                if (e.State > 14600 && e.State < 14700) { Player.BlinkTimer = -10; Player.LightBlink = 1; }
                if (PC.X < e.Room.X + 448 * RS) e.State = 20000;
            }
        }
    }

    /// <summary>BODYLOG=1: how far each intro body's feet are off the floor under it.</summary>
    public void LogIntroBodies(string tag)
    {
        if (System.Environment.GetEnvironmentVariable("BODYSHOT") is { Length: > 0 } dir) { System.IO.Directory.CreateDirectory(dir); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, tag.Split(' ')[0] + ".png")); }
        for (int i = 0; i <= 4; i++)
            if (_in[i] is { } n && IsInstanceValid(n))
            {
                var g = n.GlobalPosition;
                var hit = GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(g + Vector3.Up * 0.3f, g + Vector3.Down * 5f, 1));
                string gap = hit.Count > 0 ? (g.Y - ((Vector3)hit["position"]).Y).ToString("0.00") + "m" : "none";
                float lowBone = float.MaxValue;
                foreach (var sk in n.FindChildren("*", "Skeleton3D", true, false))
                {
                    var skel = (Skeleton3D)sk;
                    for (int bi = 0; bi < skel.GetBoneCount(); bi++) lowBone = Mathf.Min(lowBone, (skel.GlobalTransform * skel.GetBoneGlobalPose(bi)).Origin.Y);
                }
                string boneGap = hit.Count > 0 && lowBone < float.MaxValue ? (lowBone - ((Vector3)hit["position"]).Y).ToString("0.00") + "m" : "-";
                GD.Print($"bodylog {tag} in[{i}] {n.Type} st {n.State} fr {n.Frame:0} grav {n.Gravity} floor {n.IsOnFloor()} drop {n.DropSpeed:0.000} gap {gap} lowest bone {boneGap} mask {n.CollisionMask}");
            }
    }

    /// <summary>Back out of the chamber: SCP-173 takes the guard on the balcony and goes up the vent,
    /// and you're in the start room's chamber.</summary>
    void Vent(EventInstance e, NpcHuman balcony)
    {
        var r = e.Room;
        var s173 = Scp173!;
        float before = e.State;
        e.State = Mathf.Min(e.State + 1, 30000);
        if (e.State < 20100) { Player.CameraShake = 2; return; }
        if (e.State < 20200)
        {
            if (e.State > 20105 && before <= 20105)
            {
                Sfx.Play2D(this, @"SFX\Room\Intro\Bang3.ogg");
                balcony.PlaceAt(new Vector3(r.X - 160 * RS, balcony.B.Y + 0.1f, r.Z + 1280 * RS));
                Sfx.Play3D(balcony, @"SFX\Room\Intro\Guard\Balcony\OhSh.ogg", 20);
            }
            if (e.State > 20105)
            {
                s173.Idle = 1;
                s173.PlaceAt(new Vector3(r.X - 608 * RS, r.Y + 480 * RS, r.Z + 1312 * RS));
                balcony.Yaw = YawTo(balcony.B, B(s173.GlobalPosition));
            }
            Player.BlinkTimer = -10; Player.LightBlink = 1; Player.CameraShake = 3;
        }
        else if (e.State < 20300)
        {
            // the guard opens fire (SCP-173 stays put on the rail, idle, until the lights go)
            s173.Idle = 1;
            s173.PlaceAt(new Vector3(r.X - 608 * RS, r.Y + 480 * RS, r.Z + 1312 * RS));
            balcony.Yaw = YawTo(balcony.B, B(s173.GlobalPosition));
            balcony.ExtraMove = -0.002f;
            balcony.State = 2;
            if (e.State > 20260 && before <= 20260) Sfx.Play2D(this, @"SFX\Room\Intro\Light3.ogg");
        }
        else if (before < 20300)
        {
            // lights out, the guard dies, and on to the start room
            Player.BlinkTimer = -10; Player.LightBlink = 1; Player.CameraShake = 3;
            Sfx.Play2D(this, @"SFX\Room\Intro\Light2.ogg");
            Sfx.Play3D(balcony, @"SFX\SCP\173\NeckSnap2.ogg", 8);
            s173.Idle = 0;
            Sfx.Play2D(this, @"SFX\Room\Intro\173Vent.ogg");
            s173.PlaceAt(new Vector3(r.X - 400 * RS, 100, r.Z + 1072 * RS));
            if (Facility.FindRoom("start") is { } start)
            {
                float x = start.X + 3712 * RS, y = 384 * RS, z = start.Z + 1312 * RS;
                var pc = PC;
                PutPlayer(x + (pc.X - r.X), y + pc.Y + 0.4f, z + (pc.Z - r.Z));
                Player.DropSpeed = 0;
                for (int i = 0; i <= 2; i++)
                    if (_in[i] is { } n)
                    {
                        n.PlaceAt(new Vector3(x + (n.B.X - r.X), y + n.B.Y + 0.4f, z + (n.B.Z - r.Z)));
                        // CB drops them from there; ours hung in the air (user 2026-12-18, after the intro): set them on
                        // the floor and keep them there, as the no-intro start does
                        if (n.State == 6 || n.State == 8) { SnapToFloor(n); n.Gravity = false; }
                    }
                balcony.State = 8;
                if (_events.Find(x2 => x2.Name == "alarm" && x2.Room == start) is { } alarm)
                {
                    var an = Npcs(alarm);
                    an[0] = balcony;   // r\NPC[0] = the guard
                    an[1] = _in[6];    // r\NPC[1] = the scientist
                }
                for (int i = 3; i <= 4; i++) { _in[i]?.QueueFree(); _in[i] = null; }
                IntroCoopOver(r, new Vector3(x, y, z));   // co-op: the others along with the host (the ones shot or killed: SCP-173's chamber)
                PlayerRoom = start; Facility.PlayerRoom = start;
                if (Atmosphere != null) Atmosphere.Outdoor = null;
                _chamberHum?.Stop();
                _173DragSnd?.Stop();
                e.State2 = 1;
                _introDone = true;
            }
        }
    }
}
