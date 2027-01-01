using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using S = ScpcbD.Sim.Map.SubLevelSpecs;

namespace ScpcbD.Game.Events;

/// <summary>The sub-levels' lifts and stairs (World/Shafts.cs), each tick.</summary>
public partial class EventSystem
{
    readonly System.Collections.Generic.Dictionary<Shaft, EventInstance> _shaftEv = new(); int _shaftLook; int _shaftItems; bool _shaftsUp;
    /// <summary>The local player on the stairs: every machine moves its own.</summary>
    void ShaftPlayer()
    {
        if (!_shaftsUp) { _shaftsUp = true; VisualStreamer.ExpectNothing(); Shafts.Build(Facility); Shafts.Restore(); }
        if (Shafts.All.Count == 0) return; float half = 0.3f * Units.BlitzToMeters; var feet = Player.GlobalPosition - Vector3.Up * half; bool alive = Player.KillTimer >= 0;
        if (alive && Shafts.Past(feet) is { } to) { Player.Shift(to.at + Vector3.Up * half, Mathf.DegToRad(to.turn)); Facility.UpdatePlayerRoom(Player.GlobalPosition); if (Shafts.Log) GD.Print($"[shaft] player crosses at {feet:0.0} to {to.at:0.0}"); feet = to.at; }
        // near a lift or stairs: the other floor round the far end is got ready (it froze for a second on arriving, user 2026-12-31)
        if (++_shaftLook % 10 == 0) VisualStreamer.Expect("shaft", Shafts.All.SelectMany(s => new[] { (a: s.Up, b: s.Down), (a: s.Down, b: s.Up) }).Where(w => w.a.GlobalPosition.DistanceTo(feet) < 30).Select(w => w.b.GlobalPosition).ToArray());
        StairMood(alive ? Shafts.OnStairs(feet) : null); LiftPanels(alive);
    }

    /// <summary>A joiner's: the lift they've mended, told to the host.</summary>
    public System.Action<int>? LiftMended; /// <summary>A click on the monitor in a car: Euclid saves there.</summary>
    public System.Action? ScreenClick; bool _panelWas; LiftPanel.Box? _panelGo;
    /// <summary>The panels by the lifts (every machine, its own player): a failed one opens, and its wiring is put right on it.</summary>
    void LiftPanels(bool alive)
    {
        if (LiftPanel.Instance is not { } ui || !IsInstanceValid(ui)) { var cl = new CanvasLayer { Layer = 41 }; AddChild(cl); cl.AddChild(ui = new LiftPanel { Name = "LiftPanel" }); ui.Fixed = s => { if (ScpcbD.Net.CoopNet.IsClient) LiftMended?.Invoke(Shafts.All.IndexOf(s)); else Mend(s); }; }
        if (_mendTest && ScpcbD.Net.CoopNet.IsClient && ++_mendT == 700) { GD.Print($"[mendtest] joiner: lift 0 broken {Shafts.All[0].Broken}, mending"); ui.Fixed?.Invoke(Shafts.All[0]); } if (_mendTest && _mendT is 690 or 900) GD.Print($"[mendtest] {_mendT}: lift 0 broken {Shafts.All[0].Broken}"); ui.Player = Player; bool down = Input.IsMouseButtonPressed(MouseButton.Left), click = down && !_panelWas && Input.MouseMode == Input.MouseModeEnum.Captured && Player.Playable; _panelWas = down; var eye = Player.Camera.GlobalPosition;
        foreach (var s in Shafts.All)
        {
            if (ScpcbD.Net.CoopNet.IsClient && s.Breaker is { } br) { s.Broken = !br.On; s.Ai = s.AiLever is { On: false } ? 1 : 0; }   // (theirs is what the host's is)
            for (int i = 0; i < s.Monitors.Length; i++)
            {
                var m = s.Monitors[i]; m.Show(s, eye, Electronics.Now); if (!alive || ui.IsOpen || !LiftPanel.Seen(m.Node, Player, 2.4f, 0.95f)) continue; if (Interaction != null) Interaction.EventHand = m.Node; if (!click) continue;
                Sfx.Play2D(this, "SFX\\Interact\\Button.ogg"); if (m.Noise) Messages.Show("Nothing on it but noise.", 70 * 4); else { if (s.Ai > 0) Messages.Show("It watches you do it.", 70 * 4); ScreenClick?.Invoke(); }
            }
            for (int i = 0; i < s.Panels.Length; i++)
            {
                var b = s.Panels[i]; LiftPanel.Show(b, s.Fault, eye); if (_panelGo == b && (!s.Fault || !b.Open || !alive)) _panelGo = null; if (_panelGo == b && b.Swing >= 1 && !ui.IsOpen) { _panelGo = null; ui.Open(s, i == 0, Player.Inv?.SelectedItem?.Data.TempName is ScpcbD.Annex.Scp117.Temp or "hack117"); } if (!alive || ui.IsOpen) continue; var to = b.Node.GlobalPosition + b.Node.GlobalBasis.Z * 0.1f - eye; if (to.Length() > 1.9f || to.Normalized().Dot(-Player.Camera.GlobalBasis.Z) < 0.86f) continue;
                if (Interaction != null) Interaction.EventHand = b.Node; if (!click) continue;
                // the cover first; then its wiring, if there's anything wrong with it
                if (s.Fault) { LiftPanel.Cover(b, true); _panelGo = b; } else { LiftPanel.Cover(b, !b.Open); if (b.Open) Messages.Show("The lamp is green. The lift is running.", 70 * 4); }
            }
        }
    }
    /// <summary>It runs again, whichever panel it was mended at.</summary>
    public void Mend(Shaft s) { if (s.Ai > 0) Release(s, "The face looks surprised, and is gone."); if (!s.Broken || s.Breaker is not { } b) return; b.Pitch = 80; b.Refresh(); if (Shafts.Log) GD.Print($"[shaft] {s.P.Sub}/{s.P.Index} mended at a panel"); }

    // ---- SCP-087's dark on them, and now and then its crying from below (user 2026-12-31)
    const float CryOdds = 1 / 12f; static readonly bool CryAlways = System.Array.IndexOf(CmdArgs.All, "--shaftcry") >= 0;
    OmniLight3D? _stairGlow; AudioStreamPlayer? _stairCry; (float, float, Color, Color, float)? _stairMine; bool _stairRolled, _stairOn; float _stairQuiet;
    void StairMood(float? y)
    {
        _stairQuiet -= 1; bool on = y != null;
        if (on != _stairOn)
        {
            _stairOn = on; if (Shafts.Log) GD.Print($"[shaft] {(on ? "onto" : "off")} the stairs");
            if (on && Atmosphere is { Outdoor: null }) Atmosphere.Outdoor = _stairMine = (0.3f, 3.6f, Colors.Black, new Color(0.05f, 0.05f, 0.055f), 5.4f);
            if (!on) { if (Atmosphere != null && _stairMine != null && Atmosphere.Outdoor == _stairMine) Atmosphere.Outdoor = null; _stairMine = null; _stairRolled = false; }
            if (on && _stairGlow == null) AddChild(_stairGlow = new OmniLight3D { LightColor = new Color(1f, 0.9f, 0.78f), LightEnergy = 0.75f, OmniRange = 4.4f, OmniAttenuation = 1.5f, LightVolumetricFogEnergy = 0 });
            if (_stairGlow != null) _stairGlow.Visible = on;
        }
        if (on && _stairGlow != null) _stairGlow.GlobalPosition = Player.Camera.GlobalPosition + new Vector3(0, 0.12f, 0);
        // rolled once a trip, when they're properly between the doors; never twice in four minutes
        if (on && !_stairRolled && y > 1 && y < 7)
        {
            _stairRolled = true;
            if ((CryAlways || _stairQuiet <= 0 && System.Random.Shared.NextDouble() < CryOdds) && Sfx.Get(ScpcbD.Annex.AnnexMesh.AssetPath("cry087.wav")) is AudioStreamWav w0)
            {
                _stairQuiet = 70 * 240; var w = (AudioStreamWav)w0.Duplicate(); w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopEnd = (int)(w.GetLength() * w.MixRate);
                _stairCry?.QueueFree(); AddChild(_stairCry = new AudioStreamPlayer { Stream = w, VolumeDb = -60, Autoplay = true }); if (Shafts.Log) GD.Print("[shaft] crying from below");
            }
        }
        if (_stairCry != null) { _stairCry.VolumeDb = Mathf.MoveToward(_stairCry.VolumeDb, on ? -24f + 1.5f * Mathf.Sin(Time.GetTicksMsec() / 2300f) : -62f, (on ? 20f : 40f) / 70f); if (!on && _stairCry.VolumeDb <= -60) { _stairCry.QueueFree(); _stairCry = null; } }
    }

    System.Collections.Generic.IEnumerable<Node3D> ShaftUsers() { foreach (var n in AllNpcs()) if (n is IShaftUser) yield return n; if (Scp106 != null && IsInstanceValid(Scp106)) yield return Scp106; }
    /// <summary>The host's: the cars, and everybody else.</summary>
    void ShaftTick()
    {
        if (Shafts.All.Count == 0) return; if (_repair) RepairTest(); if (_haunt != null) HauntTest(); SurgeTick(); TakingTick(); if (_breakAll || _liftSay) LiftSay(); if (_liftShots != null) LiftShots(_liftShots); Shafts.Held.Clear(); float half = 0.3f * Units.BlitzToMeters;
        foreach (var s in Shafts.All) { s.PlayerUp = s.PlayerDown = false; foreach (var pl in Players.All.Count > 0 ? Players.All : _soloList(Player)) { if (!IsInstanceValid(pl)) continue; var f = pl.GlobalPosition - Vector3.Up * half; if (s.Here(f, true, out var l) && Shaft.InWell(l, true)) s.PlayerUp = true; else if (s.Here(f, false, out l) && Shaft.InWell(l, false)) s.PlayerDown = true; } }
        foreach (var n in ShaftUsers())
        {
            var u = (IShaftUser)n; var at = n.GlobalPosition; if (n is not CharacterBody3D && Shafts.Carried(at) is { } went) n.GlobalPosition = at = went;
            if (Shafts.Settle(at) is { } t) { n.GlobalPosition = at = t; if (Shafts.Log) GD.Print($"[shaft] {n.Name} crosses on the stairs to {t:0.0}"); }
            if (u.ShaftNext is not { } next) continue;
            if (u.RidesLifts && Shafts.Holds(at, next)) { Shafts.Held.Add(n.GetInstanceId()); continue; }
            if (Shafts.Twin(at, next) is { } same) u.ShaftSwap(same);
        }
        foreach (var s in Shafts.All)
        {
            if (s.UpDoor is not { } a || s.DownDoor is not { } b) continue; if (!_shaftEv.TryGetValue(s, out var e)) _shaftEv[s] = e = new EventInstance { Name = "shaft", Room = s.P.Up! };
            if (_taking?.S == s) { a.Locked = b.Locked = true; a.IsElevatorDoor = b.IsElevatorDoor = 0; s.Want = 0; continue; }
            // mended (Mend), or as a save had it
            if (s.Breaker is { } br && IsInstanceValid(br) && br.On == s.Broken && Mathf.Abs(s.State) < 1.5f)
            {
                s.Broken = !br.On; a.Locked = b.Locked = false; s.Want = 0; if (Player.GlobalPosition.DistanceTo(br.GlobalPosition) < 5) Messages.Show(s.Broken ? "The lift's panel goes dark." : "The panel's lamp goes green. Somewhere behind the wall the lift motor winds up again.", 70 * 5);
                if (Shafts.Log) GD.Print($"[shaft] {Facility.Layout.Regions[s.P.Sub].Label}/{s.P.Index} {(s.Broken ? "switched off" : "runs again")}");
            }
            if (s.Broken) { if (s.Ai > 0) Release(s, null); a.Locked = b.Locked = true; a.IsElevatorDoor = b.IsElevatorDoor = 0; s.Want = 0; continue; }
            if (a.Open && a.OpenState >= 180 || b.Open && b.OpenState >= 180) s.Dwell += 1; else s.Dwell = 0;
            // called by somebody other than a player: the car stands three seconds at a floor first
            DoorNode? want = s.Want == 1 ? a : s.Want == 2 ? b : null; if (want is { Open: true }) { s.Want = 0; want = null; } else if (want != null && s.Dwell < 70 * 3) want = null;
            Try106(s, a, b); if (_taking?.S == s) continue; if (AiTick(s, a, b, ref want) || s.Broken) continue;
            float was = s.State; s.State = UpdateElevators(s.State, a, b, B(s.Of(true) * new Vector3(S.Cabin.X, 1.6f, S.Cabin.Z)), B(s.Of(false) * new Vector3(S.Cabin.X, 1.6f, S.Cabin.Z)), e, want, s);
            // SCP-079, in the rare ride: likelier with a copy of it loose in the network
            if (s.Ai <= 0 && Mathf.Abs(was) < 120 && Mathf.Abs(s.State) >= 120 && Free079 && ScpcbD.Annex.AnnexScp079.ShutsDoors && Rand(1, ScpcbD.Annex.AnnexScp079.Out ? 8 : 30) == 1 && InCar(s, s.State < 0).Count > 0) Seize(s);
            if (Mathf.Abs(was) > 400 && s.State == 0) { Shafts.Rides++; s.Want = 0; if (Shafts.Log) GD.Print($"[shaft] {Facility.Layout.Regions[s.P.Sub].Label}/{s.P.Index}: the car is {(was < 0 ? "down" : "up")}"); if (Rand(1, 40) == 1) Break(s); }
        }
        if (++_shaftItems % 30 == 0) foreach (var it in Facility.Items) if (IsInstanceValid(it) && !it.Data.Picked && Shafts.Settle(it.GlobalPosition) is { } m) it.GlobalPosition = m;
    }
    // --liftbreakall: every lift failed at tick 150; --liftsay: how each stands at tick 90 (a save's round trip)
    static readonly bool _mendTest = System.Array.IndexOf(CmdArgs.All, "--liftmendtest") >= 0; int _mendT;   // a joiner mends the first lift
    static readonly bool _breakAll = System.Array.IndexOf(CmdArgs.All, "--liftbreakall") >= 0, _liftSay = System.Array.IndexOf(CmdArgs.All, "--liftsay") >= 0; int _baT;
    void LiftSay() { _baT++; if (_breakAll && _baT == 150) foreach (var s in Shafts.All) Break(s); if (_baT is 90 or 200 && _liftSay) GD.Print($"[liftsay] {_baT}: {string.Join(" ", Shafts.All.Select(s => $"{s.P.Sub}/{s.P.Index}:{(s.Broken ? "failed" : "runs")}/{s.Breaker?.Pitch:0}"))}"); }
    // --liftshots=DIR: a failed lift's panels on both floors, the screen, a short, and the circuit made
    static readonly string? _liftShots = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--liftshots="))?[12..]; int _lsT;
    void LiftShots(string dir)
    {
        var s = Shafts.All[0]; int t = ++_lsT; var ui = LiftPanel.Instance!; void Snap(string n) { System.IO.Directory.CreateDirectory(dir); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{n}.png"); } void Stand(bool up, float x, float z, float yaw, float pitch) { var o = s.Of(up); Player.Teleport(o * new Vector3(x, 0.62f, z), o.Basis.GetEuler().Y + Mathf.DegToRad(yaw)); Player.SetPitch(Mathf.DegToRad(pitch)); }
        if (t == 100) { Stand(true, 1.6f, 6.2f, 4, 0); PlayerController.GodMode = true; } if (t == 150) Snap("a_runs"); if (t == 151) Break(s); if (t == 152) Stand(true, 1.35f, 4.1f, 5, -8); if (t is > 160 and < 230 && s.Panels[0].Spark.LightEnergy > 2 && t % 2 == 0) Snap("b_failed"); if (t == 230) Snap("c_failed"); if (t == 231) Stand(false, 1.35f, 4.3f, 5, -8); if (t == 280) Snap("d_lower");
        if (t == 281) ui.Open(s, false); if (t == 300) Snap("e_screen"); if (t == 301) for (int k = 0; k < 40; k++) { if (ui.Now.Loose(ui.Now.Live()).Count > 0) break; ui.Turn(0, ui.Now.Supply); } if (t == 302) ui.Throw(); if (t == 306) Snap("f_short"); if (t == 360) { ui.Now.Solve(); } if (t == 375) Snap("g_wired"); if (t == 376) ui.Throw(); if (t == 400) Snap("h_holds"); if (t == 520) { Snap("i_after"); GD.Print($"[liftshots] broken {s.Broken}, screen open {ui.IsOpen}"); FastExit.Quit(GetTree()); }
    }
    // --shaftrepair (headless): a lift broken, then mended at its lower panel
    static readonly bool _repair = System.Array.IndexOf(CmdArgs.All, "--shaftrepair") >= 0; int _repT;
    void RepairTest()
    {
        var s = Shafts.All[0]; _repT++; string Say() => $"broken {s.Broken} works {Shafts.Works(s.P)} breaker {s.Breaker?.Pitch:0} up door locked {s.UpDoor?.Locked} open {s.UpDoor?.Open} state {s.State:0} saved {Shafts.Save().Split(';')[0]}";
        if (_repT == 100) GD.Print($"[repair] before: {Say()}"); if (_repT == 101) Break(s); if (_repT == 160) GD.Print($"[repair] failed: {Say()}"); if (_repT == 161)
        {
            int ok = 0, big = 0; for (int k = 0; k < 400; k++) { var (gw, gh) = (k % 4) switch { 0 => (4, 3), 1 => (5, 4), 2 => (6, 4), _ => (6, 5) }; var q = new LiftPanel.Wiring(gw, gh, k); if (q.Done) big++; if (q.Solve()) ok++; } GD.Print($"[repair] of 400 wirings {ok} solved, {big} came ready solved");
            var ui = LiftPanel.Instance!; ui.Open(s, false); float hurt = Player.Injuries; ui.Throw(); GD.Print($"[repair] switch thrown unwired: hurt {Player.Injuries - hurt:0.00}, open {ui.IsOpen}"); ui.Now.Solve(); GD.Print($"[repair] wired: {ui.Now.Done}"); ui.Throw();
        }
        if (_repT == 320) { GD.Print($"[repair] mended: {Say()}"); s.Want = s.UpDoor!.Open ? 2 : 1; } if (_repT == 1600) { GD.Print($"[repair] after a call: rides {Shafts.Rides} {Say()}"); FastExit.Quit(GetTree()); } if (_repT is > 320 and < 1600 && Shafts.Rides == 0) s.Want = _repT < 900 ? (s.UpDoor!.Open ? 2 : s.Want) : s.Want;
    }
    /// <summary>It stops until its wiring is put right at one of its panels, its doors as they are: the stairs, then.</summary>
    public void Break(Shaft s)
    {
        s.Broken = true; if (s.Breaker is { } br && IsInstanceValid(br)) { br.Pitch = -80; br.Refresh(); } foreach (var d in new[] { s.UpDoor, s.DownDoor }) if (d != null) { d.Locked = true; Sfx.Play3D(d, "SFX\\Door\\DoorError.ogg", 10); if (Player.GlobalPosition.DistanceTo(d.GlobalPosition) < 5) Messages.Show("The lift shudders, and its panel goes dark. Something in the control panel beside it is spitting sparks.", 70 * 6); }
        if (Shafts.Log) GD.Print($"[shaft] {Facility.Layout.Regions[s.P.Sub].Label}/{s.P.Index} has broken down");
    }
}
