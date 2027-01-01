using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Annex;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;
using S = ScpcbD.Sim.Map.SubLevelSpecs;

namespace ScpcbD.Game.Events;

/// <summary>
/// What goes wrong with the sub-levels' lifts besides wear (user 2026-12-31): SCP-106 goes through the panel when somebody it's chasing tries to use
/// one, and takes them if they're in the car; SCP-079 now and then gets into a panel and has the lift for a while; SCP-169's breath and a generator
/// overload can trip one.
/// </summary>
public partial class EventSystem
{
    // ---------------------------------------------------------------- SCP-106
    sealed class Taking { public Shaft S = null!; public bool Up, Sealed, Hit, Took; public float T, At; public int Phase; public readonly List<PlayerController> Fallen = new(); public MeshInstance3D? Rot; }
    Taking? _taking; readonly List<(Shaft s, MeshInstance3D m)> _rots = new();
    const float Hunt = 18;   // metres: near enough that the lift is a way out from him

    List<PlayerController> LiftPlayers() => Players.All.Count > 0 ? Players.All.Where(p => IsInstanceValid(p) && p.KillTimer >= 0).ToList() : _soloList(Player).Where(p => p.KillTimer >= 0).ToList();
    List<PlayerController> InCar(Shaft s, bool up) => LiftPlayers().Where(p => s.Here(p.GlobalPosition - Vector3.Up * 0.3f * Units.BlitzToMeters, up, out var l) && Shaft.InCar(l)).ToList();

    /// <summary>Somebody he's after, at this lift: riding it with the doors shut, or calling it.</summary>
    void Try106(Shaft s, DoorNode a, DoorNode b)
    {
        if (_taking != null || Scp106 is not { } o || !IsInstanceValid(o) || o.Idle || !o.ChasesPlayer || o.State > -10 || o.Player is not { } p || !IsInstanceValid(p) || p.KillTimer < 0 || p.FallTimer < 0) return;
        var d = p.GlobalPosition - o.GlobalPosition; if (Mathf.Abs(d.Y) > 3 || d.Length() > Hunt) return;
        for (int i = 0; i < 2; i++)
        {
            bool up = i == 0; if (!s.Here(p.GlobalPosition, up, out var l)) continue; var door = up ? a : b; var pressed = p.Act?.PressedDoor ?? (p == Player ? Interaction?.PressedDoor : null);
            bool inside = Shaft.InCar(l) && !a.Open && !b.Open && a.OpenState <= 0 && b.OpenState <= 0 && Mathf.Abs(s.State) > 40; if (!inside && (pressed != door || Shaft.InCar(l))) continue;
            _taking = new Taking { S = s, Up = up, Sealed = inside }; o.Idle = true; o.PathStatus = 0; o.CurrSpeed = 0; if (s.Ai > 0) Release(s, null); if (Shafts.Log) GD.Print($"[lift106] {(inside ? "the car is sealed" : "he makes for the panel")} at {s.P.Sub}/{s.P.Index}, {d.Length():0.0} m off"); return;
        }
    }

    /// <summary>His corrosion on a wall (local to the room), growing.</summary>
    MeshInstance3D Rot(Shaft s, bool up, Vector3 at, float yaw)
    {
        var m = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One * 2 }, Position = at, RotationDegrees = new Vector3(0, yaw, 0), Scale = Vector3.One * 0.05f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { AlbedoTexture = TextureCache.Load(GamePaths.Resolve("GFX\\decal1.png")), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, RenderPriority = 1 } };
        (up ? s.Up : s.Down).AddChild(m); _rots.Add((s, m)); return m;
    }

    /// <summary>He stands at a place in the room (local, on the floor), facing another.</summary>
    static void Put106(Npc106 o, Shaft s, bool up, Vector3 l, Vector3 look)
    {
        var g = s.Of(up) * (l + Vector3.Up * 0.3f); o.GlobalPosition = g; Face106(o, s.Of(up) * look);
    }
    static void Face106(Npc106 o, Vector3 at) { var d = at - o.GlobalPosition; if (new Vector2(d.X, d.Z).LengthSquared() > 0.001f) o.Yaw = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)); }

    void TakingTick()
    {
        for (int i = _rots.Count - 1; i >= 0; i--) { var (rs, rm) = _rots[i]; if (!IsInstanceValid(rm)) { _rots.RemoveAt(i); continue; } if (_taking?.S != rs && !rs.Broken) { rm.QueueFree(); _rots.RemoveAt(i); continue; } if (rm.Scale.X < 1) rm.Scale = Vector3.One * Mathf.Min(1, rm.Scale.X + 0.006f); }
        if (_taking is not { } k) return; if (Scp106 is not { } o || !IsInstanceValid(o) || WorldState.Contained106) { _taking = null; return; }
        k.T += 1; k.At += 1; var s = k.S; float wall = S.Cabin.X - S.CabinHalf; void Next() { k.Phase++; k.At = 0; }
        if (k.Sealed)
        {
            var who = InCar(s, k.Up); var start = new Vector3(wall - 1.0f, 0, S.Cabin.Z); var car = new Vector3(S.Cabin.X, 0, S.Cabin.Z);
            foreach (var p in who) if (!k.Fallen.Contains(p)) { if (Rand(1, 5) == 1) p.LightBlink = Mathf.Max(p.LightBlink, 0.4f + (float)System.Random.Shared.NextDouble()); }
            switch (k.Phase)
            {
                case 0:   // the car stops dead
                    Put106(o, s, k.Up, start, car); o.Visible = false; k.Rot = Rot(s, k.Up, new Vector3(wall + 0.05f, 1.15f, S.Cabin.Z), 90); Sfx.Play3D(k.Rot, "SFX\\SCP\\106\\Decay0.ogg", 14); foreach (var p in who) { using var f = Players.FocusOn(p); p.CameraShake = Mathf.Max(p.CameraShake, 7); AnnexModule.Say("The car stops dead. The doors won't move. The wall beside the panel is turning black.", 6); } Next(); break;
                case 1: if (k.At == 70) Sfx.Play3D(k.Rot!, $"SFX\\SCP\\106\\WallDecay{Rand(1, 3)}.ogg", 14); if (k.At > 130) { o.Visible = true; Sfx.Play3D(o, "SFX\\SCP\\106\\Laugh.ogg", 14); Next(); } break;
                case 2:   // out of the wall
                    Put106(o, s, k.Up, start with { X = Mathf.Lerp(start.X, wall + 0.55f, Mathf.Min(1, k.At / 150)) }, car); o.AnimateExt(284, 333, 0.3f); if (k.At >= 150) Next(); break;
                case 3:   // and to them
                {
                    if (who.OrderBy(p => p.GlobalPosition.DistanceSquaredTo(o.GlobalPosition)).FirstOrDefault() is not { } near) { End106(false); return; }
                    var d = near.GlobalPosition - o.GlobalPosition; d.Y = 0; Face106(o, near.GlobalPosition); if (d.Length() > 0.95f && k.At < 300) { o.GlobalPosition += d.Normalized() * 0.022f; o.AnimateExt(284, 333, 0.45f); } else { o.Frame = 105; Next(); } break;
                }
                case 4:
                    o.AnimateExt(105, 110, 0.15f, false); if (k.At < 34) break; Sfx.Play3D(o, "SFX\\Character\\D9341\\Damage2.ogg", 14); Sfx.Play3D(o, "SFX\\Horror\\Horror5.ogg", 14); Sfx.Play3D(o, "SFX\\SCP\\106\\Laugh.ogg", 14);
                    foreach (var p in who) { p.Fall(); k.Fallen.Add(p); } Next(); break;
                case 5:   // down, one after another, as whenever he catches somebody
                    for (int i = k.Fallen.Count - 1; i >= 0; i--) { var p = k.Fallen[i]; if (!IsInstanceValid(p) || p.KillTimer < 0) { k.Fallen.RemoveAt(i); continue; } if (p.FallTimer >= -250) continue; k.Fallen.RemoveAt(i); k.Took = true; using var f = Players.FocusOn(p); o.OnCatch?.Invoke(); }
                    if (k.Fallen.Count == 0 || k.At > 700) End106(k.Took); break;
            }
            return;
        }
        // through the panel on the lobby's wall, and out of it again
        var front = new Vector3(S.BreakerX, 0, S.LobbyZ + 0.75f); var behind = front with { Z = S.LobbyZ - 0.9f };
        switch (k.Phase)
        {
            case 0:
            {
                var to = s.Of(k.Up) * (front + Vector3.Up * 0.3f); var d = to - o.GlobalPosition; Face106(o, to); if (d.Length() < 0.12f || k.At > 420) { Put106(o, s, k.Up, front, behind); k.Rot = Rot(s, k.Up, new Vector3(S.BreakerX, 1.3f, S.LobbyZ + 0.108f), 0); Sfx.Play3D(k.Rot, $"SFX\\SCP\\106\\WallDecay{Rand(1, 3)}.ogg", 14); Next(); break; }
                o.GlobalPosition += d.Normalized() * Mathf.Min(0.05f, d.Length()); o.AnimateExt(284, 333, 0.7f); break;
            }
            case 1: Put106(o, s, k.Up, front.Lerp(behind, Mathf.Min(1, k.At / 90)), behind + Vector3.Forward); o.AnimateExt(284, 333, 0.3f); if (k.At >= 90) { o.Visible = false; Break(s); Next(); } break;
            case 2: if (k.At == 300) Sfx.Play3D(k.Rot!, "SFX\\SCP\\106\\Laugh.ogg", 14); if (k.At > 420) { o.Visible = true; Next(); } break;
            case 3: Put106(o, s, k.Up, behind.Lerp(front, Mathf.Min(1, k.At / 100)), front + Vector3.Back); o.AnimateExt(284, 333, 0.3f); if (k.At >= 100) End106(false); break;
        }
    }

    /// <summary>He's done with the lift: gone under with whoever he took, or after them again. It wants mending, and a shut car is opened.</summary>
    void End106(bool took)
    {
        if (_taking is not { } k) return; _taking = null; var s = k.S;
        if (Scp106 is { } o && IsInstanceValid(o)) { o.Visible = true; o.Idle = false; o.CurrSpeed = 0; o.PathStatus = 0; o.PathTimer = 0; o.State = took ? 250 : -11; o.Frame = 284; }
        if (k.Sealed) { if (!s.Broken) Break(s); s.State = k.Up ? -1 : 1; if (s.Door(k.Up) is { } d) d.Open = true; }
        if (Shafts.Log) GD.Print($"[lift106] over: took {took}");
    }

    // ---------------------------------------------------------------- SCP-079
    static bool Free079 => !AnnexScp079.Dead && !Electronics.Crashed079;
    static readonly string[] Stuck = { "\"HELLO. THIS IS ALSO ME.\"", "\"THEY WIRED THE LIFTS TO THE DOORS. THEY WIRED THE DOORS TO ME.\"", "\"YOU ARE IN A BOX. NOW THERE ARE TWO OF US.\"" };
    static readonly string[] Refused = { "\"NO.\"", "\"TAKE THE STAIRS.\"", "\"NOT YOU.\"" };

    /// <summary>It's in the lift's panel: the car stops with whoever is in it, and for a couple of minutes the lift does what it likes.</summary>
    void Seize(Shaft s)
    {
        s.Ai = 70 * 150; s.Hold = 70 * 18; s.Slam = 0; SetAi(s, true); foreach (var p in InCar(s, s.State < 0)) { using var f = Players.FocusOn(p); p.CameraShake = Mathf.Max(p.CameraShake, 4); AnnexModule.Say("The car stops. A face comes up on the monitor. " + Stuck[Rand(0, Stuck.Length - 1)], 7); }
        if (s.Monitors.Length == 2) Sfx.Play3D(s.Monitors[s.State < 0 ? 0 : 1].Node, $"SFX\\SCP\\079\\Broadcast{Rand(1, 7)}.ogg", 12); if (Shafts.Log) GD.Print($"[lift079] has {s.P.Sub}/{s.P.Index}, state {s.State:0}");
    }
    static void SetAi(Shaft s, bool on) { if (s.AiLever is { } l && IsInstanceValid(l)) { l.Pitch = on ? -80 : 80; l.Refresh(); } }
    void Release(Shaft s, string? say) { s.Ai = s.Hold = 0; SetAi(s, false); if (say != null && s.Monitors.Length == 2) foreach (var p in LiftPlayers()) { if (!s.Monitors.Any(m => m.Node.GlobalPosition.DistanceTo(p.GlobalPosition) < 6)) continue; using var f = Players.FocusOn(p); AnnexModule.Say(say, 5); } if (Shafts.Log) GD.Print($"[lift079] lets go of {s.P.Sub}/{s.P.Index}"); }

    /// <summary>One tick of SCP-079 having a lift: true while the car stands still for it. "want" is the floor it sends the car to.</summary>
    bool AiTick(Shaft s, DoorNode a, DoorNode b, ref DoorNode? want)
    {
        if (s.Ai <= 0) return false; s.Ai -= 1; s.Slam -= 1;
        if (!Free079) { Release(s, "The face on the monitor folds into a bright line."); return false; }
        // whatever upsets electronics upsets it: SCP-033's sheet, SCP-037's burst, SCP-084
        if (Electronics.Now >= 0.9f && s.Monitors.Any(m => m.Node.GlobalPosition.DistanceTo(Player.GlobalPosition) < 6)) { Release(s, "The face tears into noise and is gone. The lift is only a lift again."); return false; }
        if (s.Hold > 0)
        {
            s.Hold -= 1; bool up = s.State < 0; var who = InCar(s, up); if (Rand(1, 60) == 1) foreach (var p in who) p.LightBlink = Mathf.Max(p.LightBlink, 0.8f); a.Locked = b.Locked = true; a.IsElevatorDoor = b.IsElevatorDoor = 0; if (s.Hold > 0) return true;
            // on to where they were going, or let out where they got in
            bool back = Rand(1, 2) == 1; if (back) { s.State = up ? -1 : 1; (up ? a : b).Open = true; } foreach (var p in who) { using var f = Players.FocusOn(p); AnnexModule.Say(back ? "\"I CHANGED MY MIND.\" The doors open where you got in." : "\"GO ON, THEN.\" The car starts again.", 5); } return true;
        }
        if (s.Ai <= 0) { if (Rand(1, 2) == 1) { Release(s, null); Break(s); } else Release(s, "The monitor goes back to showing the floor."); return false; }
        // it sends the car off as they come up to it
        if (s.Slam <= 0 && (a.Open && a.OpenState >= 180 || b.Open && b.OpenState >= 180))
        {
            bool up = a.Open; var door = up ? a : b; if (InCar(s, up).Count > 0) return false; if (LiftPlayers().FirstOrDefault(p => s.Here(p.GlobalPosition, up, out _) && p.GlobalPosition.DistanceTo(door.GlobalPosition) < 3.4f) is not { } near) return false;
            s.Slam = 70 * 20; want = up ? b : a; using var f = Players.FocusOn(near); AnnexModule.Say("The doors shut in your face. From the other side, a flat voice: " + Refused[Rand(0, Refused.Length - 1)], 5);
        }
        return false;
    }

    // ---------------------------------------------------------------- SCP-169, and an overload
    /// <summary>Something that shakes the site or its power: once in so many times it trips a lift that nobody is in.</summary>
    public int TripLifts(int odds, int most, string why)
    {
        if (Shafts.All.Count == 0 || Rand(1, odds) != 1) return 0; int n = 0; foreach (var s in Shafts.All.Where(s => !s.Broken && s.Ai <= 0 && _taking?.S != s && Mathf.Abs(s.State) < 1.5f && InCar(s, true).Count + InCar(s, false).Count == 0).OrderBy(_ => System.Random.Shared.Next()).Take(Rand(1, most)).ToList()) { Break(s); n++; }
        if (Shafts.Log) GD.Print($"[lift] {why} trips {n}"); return n;
    }
    float _surge; static readonly float SurgeEvery = 70 * 60 * 35;
    /// <summary>A generator overloads somewhere: every lamp dips for some seconds. About once in 35 minutes, and one in four of them takes a lift or two along.</summary>
    void SurgeTick()
    {
        if (_surge <= 0) { if (System.Random.Shared.NextDouble() < 1 / SurgeEvery) Surge(); return; }
        _surge -= 1; foreach (var p in LiftPlayers()) if (Rand(1, 9) == 1) p.LightBlink = Mathf.Max(p.LightBlink, 0.5f + (float)System.Random.Shared.NextDouble()); if (_surge <= 0) TripLifts(4, 2, "the overload");
    }
    void Surge() { _surge = 70 * 5; Sfx.Play2D(this, "SFX\\Room\\Blackout.ogg", 0.6f); if (Shafts.Log) GD.Print("[lift] a generator overloads"); }

    // ---------------------------------------------------------------- tests: --lifthaunt=106car|106lobby|079|surge|load
    static readonly string? _haunt = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--lifthaunt="))?[12..]; int _hT; PlayerController? _hP;
    void HauntTest()
    {
        var s = Shafts.All[0]; int t = ++_hT; var o = Scp106; void Stand(float x, float z) => Player.Teleport(s.Of(true) * new Vector3(x, 0.62f, z), s.Of(true).Basis.GetEuler().Y); string St() => $"broken {s.Broken} ai {s.Ai:0} hold {s.Hold:0} state {s.State:0} doors {s.UpDoor?.Open}/{s.DownDoor?.Open} in car {InCar(s, true).Count}/{InCar(s, false).Count} room {Player.Room?.Template.Name} fall {Player.FallTimer:0} 106 {o?.State:0} idle {o?.Idle} seen {o?.Visible} | {Messages.Text}";
        if (t > 100 && t % 140 == 0) GD.Print($"[haunt] {t / 70} s: {St()}");
        if (_haunt!.StartsWith("106") && o != null)
        {
            if (t == 100) { Stand(_haunt == "106car" ? S.Cabin.X : 2.6f, _haunt == "106car" ? S.Cabin.Z : 4.4f); if (_haunt == "106lobby") { s.UpDoor!.Open = false; s.DownDoor!.Open = true; s.State = 1; } }
            if (t is 101) { o.State = -11; o.GlobalPosition = s.Of(true) * new Vector3(0, 0.3f, 14); o.Frame = 284; }
            if (t is > 101 and < 330 && _taking == null) { o.State = -11; o.GlobalPosition = s.Of(true) * new Vector3(0, 0.3f, 12); }
            if (_haunt == "106car" && t == 110) s.UpDoor!.Use(null, false); if (_haunt == "106lobby" && t is > 300 and < 330 && Interaction != null && _taking == null) { _taking = new Taking { S = s, Up = true }; o.Idle = true; }
            if (t == 1500) { GD.Print("[haunt] end"); FastExit.Quit(GetTree()); }
        }
        if (_haunt == "079") { if (t == 100) Stand(S.Cabin.X, S.Cabin.Z); if (t == 110) s.UpDoor!.Use(null, false); if (t > 110 && s.Ai <= 0 && t < 700 && Mathf.Abs(s.State) > 120) Seize(s); if (t == 2300) Stand(2.6f, 4.6f); if (t == 2310) s.Ai = Mathf.Min(s.Ai, 1200); if (t == 4000) { GD.Print("[haunt] end"); FastExit.Quit(GetTree()); } }
        if (_haunt == "surge") { if (t == 100) Surge(); if (t == 500) { int n = 0; for (int i = 0; i < 40; i++) n += TripLifts(6, 1, "SCP-169"); GD.Print($"[haunt] 40 breaths tripped {n}, failed now {Shafts.All.Count(x => x.Broken)}/{Shafts.All.Count}"); FastExit.Quit(GetTree()); } }
    }
}
