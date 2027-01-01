using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Annex;
using ScpcbD.Core;
using ScpcbD.World.Npcs;
using F = System.Globalization.CultureInfo;

namespace ScpcbD.Game;

/// <summary>--trailer=script.txt, with Godot's own --write-movie out.avi --fixed-fps 60 before the "--": plays a list of staged shots in the real game and
/// prints the movie frames each begins and ends at ("[trailer] name from to"). One command a line; places are metres in the last "in" room or module, yaw 0 = its -z:
/// in ROOM|NNN / photo NAME SECS NNN [push] / cam NAME SECS x y z yaw pitch x y z yaw pitch (screen texts hidden) / me x y z yaw pitch / play NAME ... cut /
/// walk SECS x y z [x y z ...] / look SECS yaw pitch / wait SECS / spawn KIND x y z [yaw] / test NNN ARG / item TEMP Name (taken in the hand) / press ACTION / release ACTION / god 0|1 / clear M (people within M gone)</summary>
public partial class GameRoot
{
    List<string[]>? _tr; int _trI, _trT, _trWp; Camera3D? _trCam; Transform3D _trX = Transform3D.Identity; AnnexModule? _trM; string _trPlay = ""; ulong _trFrom; float _trYaw, _trPitch; bool _trHid;
    static float TrN(string s) => float.Parse(s, F.InvariantCulture);
    void TrailerHud(bool show)
    {
        if (_trHid == !show) return; _trHid = !show;
        foreach (var c in GetTree().Root.FindChildren("*", "CanvasLayer", true, false)) if (c is CanvasLayer l) { if (!show) { l.SetMeta("tr", l.Visible); l.Visible = false; } else if (l.HasMeta("tr")) l.Visible = (bool)l.GetMeta("tr"); }
    }
    void TrailerTick(float dt)
    {
        if (_frames < 150 || CmdArgs.All.FirstOrDefault(a => a.StartsWith("--trailer=")) is not { } arg) return;
        if (_tr == null)
        {
            _tr = System.IO.File.ReadAllLines(arg[10..]).Select(l => l.Trim()).Where(l => l != "" && l[0] != '#').Select(l => l.Split(' ', System.StringSplitOptions.RemoveEmptyEntries)).ToList();
            _trCam = new Camera3D { Fov = 70, Near = 0.03f, CullMask = 0xFFFFF & ~AnnexMirror.ReflectionLayer & ~AnnexHeldView.ViewLayer }; AddChild(_trCam); AudioServer.SetBusMute(AudioServer.GetBusIndex("Music"), true); ScpcbD.Player.PlayerController.GodMode = true; if (_hud != null) _hud.Visible = false;
        }
        foreach (var s in _trSoon.Where(s => s.at <= _frames).ToList()) { _trSoon.Remove(s); s.act(); }
        for (int guard = 0; guard < 40; guard++)
        {
            if (_trI >= _tr.Count) { GD.Print("[trailer] done"); GetTree().Quit(); return; }
            var c = _tr[_trI]; float t = _trT / (float)TrHz; bool first = _trT == 0; _trT++;
            Vector3 P(int i) => _trX * new Vector3(TrN(c[i]), TrN(c[i + 1]), TrN(c[i + 2])); float baseYaw = _trX.Basis.GetEuler().Y;
            void Next() { _trI++; _trT = 0; _trWp = 0; }
            switch (c[0])
            {
                case "in":
                    _trM = ScpcbD.Annex.Annex.Current?.Modules.Find(m => m.Number == c[1]);
                    if (_trM != null) _trX = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(_trM.RootYawDeg)), _trM.W(Vector3.Zero));
                    else if (_facility.Layout.Rooms.FirstOrDefault(r => r.Template.Name == c[1]) is { } rm) _trX = _facility.RoomNodes[rm].GlobalTransform; else GD.Print($"[trailer] no room {c[1]}");
                    Next(); continue;
                case "photo": case "cam":
                {
                    float len = TrN(c[2]); Vector3 a, b; Basis q0, q1;
                    if (c[0] == "photo")
                    {
                        var m = ScpcbD.Annex.Annex.Current?.Modules.Find(x => x.Number == c[3]); if (m == null) { GD.Print($"[trailer] no SCP-{c[3]}"); Next(); continue; }
                        var (eye, at) = m.Photo; a = m.W(eye + Vector3.Up * 1.6f); var l = m.W(at); float push = c.Length > 4 ? TrN(c[4]) : 0.18f; b = a.Lerp(l, push); q0 = Basis.LookingAt(l - a); q1 = q0; _trCam!.Fov = m.PhotoFov ?? 70;
                    }
                    else { a = P(3); b = P(8); Basis E(int i) => Basis.FromEuler(new Vector3(Mathf.DegToRad(TrN(c[i + 1])), baseYaw + Mathf.DegToRad(TrN(c[i])), 0)); q0 = E(6); q1 = E(11); _trCam!.Fov = 70; }
                    // (a second first for the room to come in, out of the cut)
                    const float Pre = 1.2f; if (first) { TrailerHud(false); _player.Visible = false; }
                    if (_trT == (int)(Pre * TrHz)) _trFrom = Engine.GetProcessFrames();
                    float k = Mathf.Clamp((t - Pre) / len, 0, 1); k = Mathf.SmoothStep(0, 1, k) * 0.35f + k * 0.65f;
                    _trCam.GlobalTransform = new Transform3D(new Basis(q0.GetRotationQuaternion().Slerp(q1.GetRotationQuaternion(), k)), a.Lerp(b, k)); _trCam.Far = Mathf.Max(60, _player.Camera.Far); _trCam.MakeCurrent();
                    _player.BlinkTimer = 500; _player.Teleport(_trCam.GlobalPosition + Vector3.Down * 1.4f, _trCam.GlobalRotation.Y); _player.YawDeg = Mathf.RadToDeg(_trCam.GlobalRotation.Y); _player.PitchDeg = 0; _facility.PlayerRoom = _facility.RoomAt(_trCam.GlobalPosition) ?? _facility.PlayerRoom; if (t > Pre) foreach (var (at, act) in _trLater.ToList()) if (t - Pre >= at) { _trLater.Remove((at, act)); act(); } _player.Velocity = Vector3.Zero;
                    if (t < Pre + len) return; GD.Print($"[trailer] {c[1]} {_trFrom} {Engine.GetProcessFrames()}"); Next(); continue;
                }
                case "me": _player.Visible = true; _player.Teleport(P(1), 0); _facility.PlayerRoom = _facility.RoomAt(P(1)); _trYaw = TrN(c[4]); _trPitch = TrN(c[5]); _player.YawDeg = Mathf.RadToDeg(baseYaw) + _trYaw; _player.PitchDeg = -_trPitch; _player.Camera.MakeCurrent(); TrailerHud(true); if (_hud != null) _hud.Visible = false; Next(); continue;
                case "play": TrailerHud(false); GameHud.Film = true; foreach (var gh in GetTree().Root.FindChildren("*", "CanvasLayer", true, false).OfType<GameHud>()) gh.Visible = true; _trPlay = c[1]; _trFrom = Engine.GetProcessFrames(); Next(); continue;
                case "cut": GD.Print($"[trailer] {_trPlay} {_trFrom} {Engine.GetProcessFrames()}"); Next(); continue;
                case "walk":
                {
                    int n = (c.Length - 2) / 3; if (t > TrN(c[1]) || _trWp >= n) { ScpcbD.Player.PlayerController.TestWalk = false; Next(); continue; }
                    var to = P(2 + _trWp * 3); var d = (to - _player.GlobalPosition) with { Y = 0 }; if (d.Length() < 0.5f) { _trWp++; return; }
                    float want = Mathf.Atan2(-d.X, -d.Z), cur = Mathf.DegToRad(_player.YawDeg); _player.YawDeg = Mathf.RadToDeg(Mathf.LerpAngle(cur, want, 0.06f)); ScpcbD.Player.PlayerController.TestWalk = Mathf.Abs(Mathf.AngleDifference(cur, want)) < 1.0f; _player.BlinkTimer = Mathf.Max(_player.BlinkTimer, 100); return;
                }
                case "look":
                {
                    float len = TrN(c[1]), k = Mathf.SmoothStep(0, 1, Mathf.Clamp(t / Mathf.Max(0.01f, len), 0, 1)); if (first) { _trYaw = _player.YawDeg; _trPitch = _player.PitchDeg; }
                    _player.YawDeg = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(_trYaw), baseYaw + Mathf.DegToRad(TrN(c[2])), k)); _player.PitchDeg = Mathf.Lerp(_trPitch, -TrN(c[3]), k); if (t < len) return; Next(); continue;
                }
                case "wait": if (t < TrN(c[1])) return; Next(); continue;
                case "test": ScpcbD.Annex.Annex.Current?.Modules.Find(m => m.Number == c[1])?.Test(c[2]); Next(); continue;
                case "out": { var om = ScpcbD.Annex.Annex.Current?.Modules.Find(m => m.Number == c[1]); if (om?.Entrance != null) { om.Entrance.Locked = false; om.Entrance.Open = true; } if (om is { CanBreach: true }) om.ForceBreach(); om?.OutTest(); Next(); continue; }
                case "open": foreach (var dn in GetTree().Root.FindChildren("*", nameof(ScpcbD.World.DoorNode), true, false)) if (dn is ScpcbD.World.DoorNode d1 && d1.GlobalPosition.DistanceTo(_trX.Origin) < TrN(c[1])) { d1.Locked = false; d1.Open = true; } Next(); continue;
                case "fire": foreach (var pg in GetTree().Root.FindChildren("*", "", true, false).OfType<ScpcbD.Player.PlayerGun>()) pg.ForceTrigger = c[1] == "1"; Next(); continue;
                case "gone":
                    if (c[1] == "096") { _events.Scp096?.QueueFree(); _events.Scp096 = null; } else if (c[1] == "173") Scp173!.PlaceAt(new Vector3(0, 500, 0)); else if (c[1] == "106") Scp106!.State = 20000;
                    else foreach (var z in GetTree().Root.FindChildren("*", "", true, false).Where(z => c[1] == "0492" && z is NpcZombie || c[1] == "ntf" && z.GetType().Name.Contains("Mtf")).ToList()) z.QueueFree();
                    Next(); continue;
                case "lamp": { _trLamp?.QueueFree(); _trLamp = null; if (c.Length > 4) { _trLamp = new OmniLight3D { LightEnergy = TrN(c[4]), OmniRange = TrN(c[5]), LightColor = new Color(1f, 0.9f, 0.78f), ShadowEnabled = true }; AddChild(_trLamp); _trLamp.GlobalPosition = P(1); } Next(); continue; }
                // (team YAW x z x z ... = the co-op bots set down there, all walking that way)
                case "team":
                {
                    int ti = 0; foreach (var cb in GetChildren().OfType<CoopBot>()) { if (2 + ti * 2 + 1 >= c.Length) break; var tp = _trX * new Vector3(TrN(c[2 + ti * 2]), 0.1f, TrN(c[3 + ti * 2])); float ty = baseYaw + Mathf.DegToRad(TrN(c[1])); cb.Bot.Teleport(tp, ty); cb.Bot.Room = _facility.RoomAt(tp); cb.Hold = true; cb.HoldCmd = new ScpcbD.Player.PlayerInput { HasLook = true, Yaw = ty, Move = new Vector2(0, -1) }; ti++; }
                    Next(); continue;
                }
                case "shake": _player.CameraShake = TrN(c[1]); Next(); continue;
                case "later": { float at = TrN(c[1]); var rest = c[1..]; _trLater.Add((at, () => TrSpawn(rest))); Next(); continue; }
                case "god": ScpcbD.Player.PlayerController.GodMode = c[1] == "1"; Next(); continue;
                case "press": Input.ActionPress(c[1]); Next(); continue;
                case "release": Input.ActionRelease(c[1]); Next(); continue;
                case "clear": foreach (var h in NpcHuman.All.Where(h => IsInstanceValid(h) && h.GlobalPosition.DistanceTo(_player.GlobalPosition) < TrN(c[1])).ToList()) h.Vanish(); Next(); continue;
                case "item": { var b = AnnexModule.ToBlitz(_player.GlobalPosition); var it = _facility.SpawnItem(string.Join(' ', c[2..]), c[1], b.X, b.Y, b.Z); if (c[1] == "p90") { it.Data.State = 50; it.Data.State2 = 200; } _inventory.PickItem(it); _inventory.SelectedItem = it; Next(); continue; }
                case "spawn": TrSpawn(c); Next(); continue;
                default: GD.Print($"[trailer] what is {c[0]}?"); Next(); continue;
            }
        }
    }
    /// <summary>The game moves 70 times a second. Filmed at --fixed-fps 70 there's one step to a picture; at 60 every sixth picture had two (user 2027-01-01: "the trailer looks janky in some places").</summary>
    const int TrHz = 70;
    readonly List<(int at, System.Action act)> _trSoon = new();
    OmniLight3D? _trLamp;
    readonly List<(float at, System.Action act)> _trLater = new();
    void TrSpawn(string[] c)
    {
                {
                    var g = _trX * new Vector3(TrN(c[2]), TrN(c[3]), TrN(c[4])); float baseYaw = Mathf.RadToDeg(_trX.Basis.GetEuler().Y); var b = AnnexModule.ToBlitz(g); float yaw = c.Length > 5 ? TrN(c[5]) : 0;
                    switch (c[1])
                    {
                        case "173": if (_events.Find("alarm") is { } al) { al.State = Mathf.Max(al.State, 2000); al.State2 = 1; } Scp173!.Visible = Scp173.ModelVisible = true; Scp173.Idle = 0; Scp173.IdleTimer = 0; Scp173.Forget(); Scp173.PlaceAt(b); Scp173.Yaw = baseYaw + yaw; break;
                        case "106": Scp106!.State = -10; Scp106.Visible = true; Scp106.B = b; break;
                        case "049": { var n = _events.Spawn049Public(b); n.State = 2; n.Idle = 0; break; }
                        case "096": { var n = new Npc096 { Name = "SCP-096", Player = _player, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable }; AddChild(n); n.PlaceAt(b); n.State = 4; _events.Scp096 = n; break; }
                        case "0492": { var z = new NpcZombie { Name = "SCP-049-2", Player = _player, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable, State = 1 }; AddChild(z); z.GlobalPosition = g; break; }
                        case var ko when ko.StartsWith("ko:"): case var up when up.StartsWith("raise:"):
                        {
                            // (ko:KIND = knocked out, comes round; raise:KIND:ROLL[:FRAME] = dead, turned that far over about its own length, raised as SCP-049-2)
                            var q = c[1].Split(':'); var n = new NpcHuman { Type = q[1] switch { "guard" => NpcHuman.Kind.Guard, "sci" => NpcHuman.Kind.Clerk, _ => NpcHuman.Kind.ClassD }, Name = $"Up{_trI}", Player = _player, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable, PoseAlways = true }; AddChild(n); n.GlobalPosition = g + Vector3.Up * 0.25f; n.Yaw = baseYaw + yaw;
                            n.MakeAutonomous(q[1] switch { "guard" => HumanRole.Guard, "sci" => HumanRole.Scientist, _ => HumanRole.ClassD }, n.GlobalPosition, 0); if (q[0] == "ko") 
                            {
                                // (ko:KIND:die|hit:N = killed, or struck down again, N percent of the way up)
                                n.KnockOut(); n.KnockedOut = NpcHuman.RiseTicks + 130; if (q.Length < 4) break; float due = 1000 + TrN(q[3]); void Look() { if (!IsInstanceValid(n)) return; if (n.Frame < due) { _trSoon.Add((_frames + 1, Look)); return; } GD.Print($"[rise] {n.Name} {q[2]} at {n.Frame:0}"); if (q[2] == "die") n.Die(true); else { n.KnockOut(); n.KnockedOut = NpcHuman.RiseTicks + 90; } void Say() { if (IsInstanceValid(n)) { GD.Print($"[rise] {n.Name} f {n.Frame:0} dead {n.IsDead} ko {n.KnockedOut:0}"); _trSoon.Add((_frames + 35, Say)); } } Say(); } Look(); break;
                            }
                            n.Die(true); float roll = Mathf.DegToRad(TrN(q[2])); _trSoon.Add((_frames + 170, () =>
                            {
                                if (q.Length > 3) { n.State = 8; n.SetFrame(TrN(q[3])); }
                                _trSoon.Add((_frames + 2, () =>
                                {
                                    string pre = q[1] == "guard" ? "" : "Bip01_"; Vector3 B(string a, string b) => n.BonePos(a) ?? n.BonePos(b) ?? n.GlobalPosition; var hip = B("Bip01_Pelvis", "Hips"); var ax = (B("Bip01_Neck", "Neck") - hip).Normalized(); var body = n.BodyNode!; float y = body.GlobalPosition.Y;
                                    var t = body.GlobalTransform; var r = new Basis(ax, roll); t = new Transform3D(r * t.Basis, hip + r * (t.Origin - hip)); string lie = RisenBody.Lie(n.Frame, t); var p = lie.Split(';'); string look = RisenBody.LookOf(n, "dead"); n.Turned(); RisenBody.TestFloor = y; _events.RaiseZombie(look, lie, n.GlobalPosition, y).Passive = true;
                                })); }));
                            break;
                        }
                        case "ntf": _events.SpawnMtf(b); break;
                        default: Population.SpawnTest(c[1] switch { "guard" => HumanRole.Guard, "sci" => HumanRole.Scientist, _ => HumanRole.ClassD }, g, $"{c[1]}{_trI}", false); break;
                    }
                }
    }
}
