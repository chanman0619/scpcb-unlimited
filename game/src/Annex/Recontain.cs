using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Game.Events;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCPs put back in their cells (user 2026-12-31: "recontained scps should be able to breach again after 15 minutes", and "should only
/// start that timer if 079 reputation with the player is below a certain standard"). SCP-079 is who lets them out again: the clock of
/// one that's been put back runs only while he is Keter or worse to them (<see cref="AnnexScp079.Resents"/>), and stands still
/// while he is Euclid or Safe, or dead. Until then the cell's own failures (a lamp, a service timer, a seal) wait too.
/// It doesn't matter who put it back: guards (<see cref="AnnexModule.Recontain"/>), NTF or a player.
/// </summary>
public static class Recontainment
{
    public const float Again = 70 * 60 * 15;
    static readonly float _again = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--again=")) is { } s ? float.Parse(s[8..], CultureInfo.InvariantCulture) * 70 : Again;   // --again=SECONDS: test
    static readonly bool Log = CmdArgs.All.Contains("--containlog") || CmdArgs.All.Contains("--annexlog");
    static readonly HashSet<string> _out = new(); static readonly Dictionary<string, float> _left = new(); static int _n;
    static readonly Dictionary<string, (ulong at, float pace)> _held = new();
    /// <summary>How fast one goes with a squad that has come for it in front of it: their fire (their torches, for SCP-017) holds it back, the more of
    /// them the more; three pin it where it is and it gets nobody. 1 when nobody has. Looked at four times a second.</summary>
    public static float Held(string n, Vector3 at)
    {
        if (_held.TryGetValue(n, out var h) && ScpcbD.Core.Tick.Frame - h.at < 17) return h.pace;
        float p = NpcHuman.Covering(n, at) switch { 0 => 1, 1 => 0.55f, 2 => 0.25f, _ => 0 }; _held[n] = (ScpcbD.Core.Tick.Frame, p); return p;
    }
    public static void Reset() { _held.Clear(); _out.Clear(); _left.Clear(); _hubOpened.Clear(); _n = 0; }
    public static string Describe() => $"out [{string.Join(" ", _out)}] held [{string.Join(" ", _left.Select(k => $"{k.Key}:{k.Value / 70:0}s"))}] 079 {AnnexScp079.StandingName}{(AnnexScp079.Resents ? " resents" : "")}";
    public static void Save(Dictionary<string, string> into) { into["Annex.hubdoors"] = string.Join("|", _hubOpened); if (_left.Count > 0) into["Annex.again"] = string.Join("|", _left.Select(k => $"{k.Key}={k.Value.ToString("0", CultureInfo.InvariantCulture)}")); }
    public static void Load(Dictionary<string, string> from)
    {
        Reset(); if (from.TryGetValue("Annex.hubdoors", out var hd)) _hubOpened.UnionWith(hd.Split('|', StringSplitOptions.RemoveEmptyEntries));
        if (!from.TryGetValue("Annex.again", out var s)) return;
        foreach (var p in s.Split('|')) if (p.Split('=') is { Length: 2 } kv && float.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) _left[kv[0]] = v;
    }

    /// <summary>Every tick on the machine that runs the game (the host's); does its work once a second.</summary>
    public static void Tick(EventSystem ev)
    {
        if (++_n % 70 != 0) return;
        if (ev.Scp173 is { } s && GodotObject.IsInstanceValid(s)) One("173", s.Idle < 3, null, () => Free173(ev));
        if (ev.Scp106 is { } o && GodotObject.IsInstanceValid(o)) One("106", !WorldState.Contained106, null, ev.Free106);
        if (Annex.Current is not { } a) return;
        foreach (var m in a.Modules) if (m.Root != null) HubDoor(a, m);
        foreach (var m in a.Modules) if (m.Root != null && m.AtLarge is { } loose) One(m.Number, loose, () => m.HoldIn(70 * 60 * 5), m.BreachAgain);
    }

    /// <summary>SCP-079 on his battery: any one of those that are in, out now. Its number, or null when there's none left.</summary>
    public static string? LetOneOut()
    {
        if (EventSystem.Current is not { } ev) return null;
        var can = new List<(string n, Action go)>();
        if (ev.Scp173 is { Idle: 3 }) can.Add(("173", () => Free173(ev)));
        if (ev.Scp106 != null && WorldState.Contained106) can.Add(("106", ev.Free106));
        if (Annex.Current is { } a) foreach (var m in a.Modules) if (m is not EventRoom && m.Root != null && m.AtLarge != true && (m.CanBreach || _left.ContainsKey(m.Number))) can.Add((m.Number, () => { if (m.Entrance is { } e && GodotObject.IsInstanceValid(e)) { e.Locked = false; e.Open = true; } m.BreachAgain(); }));
        if (can.Count == 0) return null;
        var (n, go) = can[Random.Shared.Next(can.Count)]; _left.Remove(n); go(); return n;
    }
    static void Free173(EventSystem ev) { if (ev.Scp173 is not { } s) return; s.Idle = 0; s.IdleTimer = 0; s.IsDead = false; s.Target = null; s.EnemyX = s.EnemyY = s.EnemyZ = 0; ev.OpenCell173(); }

    // ---- a chamber off a tram hall has the hall's Level 3 door across its way out as well: an SCP that gets out has that open too (user 2027-01-01).
    // Once each time it gets out: shut after that, it stays shut
    static readonly HashSet<string> _hubOpened = new();
    /// <summary>The tram hall's heavy door in front of a chamber; null for one that isn't off a tram hall.</summary>
    internal static DoorNode? HubDoorOf(Annex a, AnnexModule m)
    {
        var at = m.W(new Vector3(0, 0, -Sim.Map.TramHubSpecs.HeavyInset)); DoorNode? best = null; float bd = 3;
        foreach (var d in a.Facility.Doors)
            if (GodotObject.IsInstanceValid(d) && d.Data.KeyCard == Sim.Map.TramHubSpecs.HeavyKey && d.Data.Room is { } r && Sim.Map.TramHubSpecs.Is(r.Template.Name) && d.GlobalPosition.DistanceTo(at) is var far && far < bd) { best = d; bd = far; }
        return best;
    }
    /// <summary>Out of its cell, those that aren't put back (AtLarge null) too: what its event room goes by (EvOut), or its own flag.</summary>
    internal static bool Loose(AnnexModule m)
    {
        if (m.AtLarge is { } at) return at;
        var t = m.GetType();
        if (!_outBy.TryGetValue(t, out var f))
            _outBy[t] = f = t.GetProperty("EvOut") is { } p ? x => p.GetValue(x) is true : m.Number is "114" or "129" && t.GetField("_out", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) is { } o ? x => o.GetValue(x) is true : null;
        return f != null && f(m);
    }
    static readonly Dictionary<Type, Func<AnnexModule, bool>?> _outBy = new();
    static void HubDoor(Annex a, AnnexModule m)
    {
        if (!Loose(m)) { if (m.AtLarge == false) _hubOpened.Remove(m.Number); return; }   // (back in: next time again)
        if (!_hubOpened.Add(m.Number) || HubDoorOf(a, m) is not { } d || d.Open) return;
        d.NpcOpen(); if (Log) GD.Print($"[contain] SCP-{m.Number} is out: the tram hall's door is open");
    }

    static void One(string n, bool loose, Action? hold, Action free)
    {
        if (loose) { _out.Add(n); _left.Remove(n); return; }
        if (_out.Remove(n)) { _left[n] = _again; if (Log) GD.Print($"[contain] SCP-{n} is back in: {Describe()}"); }
        if (!_left.TryGetValue(n, out var t)) return;
        if (!AnnexScp079.Resents) { hold?.Invoke(); return; }
        if ((t -= 70) > 0) { _left[n] = t; hold?.Invoke(); return; }
        _left.Remove(n); free(); if (Log) GD.Print($"[contain] SCP-079 lets SCP-{n} out again");
    }
}

public abstract partial class AnnexModule
{
    /// <summary>Out of its cell now (null: one that isn't kept track of).</summary>
    public virtual bool? AtLarge => Annex.IsOut(this);
    /// <summary>What a guard does to put it back: a job at this room's own controls. Null: nothing to be done now.</summary>
    public virtual NpcHuman.StationJob? Recontain(NpcHuman h) => null;
    /// <summary>Put back a while ago: its own ways out don't open for this many ticks yet.</summary>
    public virtual void HoldIn(float ticks) { }
    /// <summary>Let out again.</summary>
    public virtual void BreachAgain() { if (CanBreach) ForceBreach(); }

    static NpcHuman? _for;
    /// <summary>Where somebody stands to reach a spot of the room (world).</summary>
    protected Vector3 Stand(Vector3 l)
    {
        l.Y = 0;
        // one that is joined up with the way in (behind a desk or a pipe there are pockets of floor that aren't)
        if (_for is { } h && GodotObject.IsInstanceValid(h))
        {
            var space = Root.GetWorld3D().DirectSpaceState; var eye = W(l + Vector3.Up * 1.2f); float Far(Vector3 s) => new Vector2(s.X - l.X, s.Z - l.Z).Length();
            foreach (var s in EntrySpots().OrderBy(Far).Take(60).OrderBy(s => Far(s) + (Far(s) > 0.5f && space.CastHits(Ray.Q(W(s + Vector3.Up * 1.2f), eye, 1)) ? 2.5f : 0)))
                return W(s with { Y = 0.05f });
        }
        Vector3 best = l; float bd = float.MaxValue;
        foreach (var s in RoomSpots(l)) { float d = new Vector2(s.X - l.X, s.Z - l.Z).LengthSquared(); if (d < bd) { bd = d; best = s; } }
        return W(best with { Y = 0.05f });
    }
    protected NpcHuman.StationJob Job(NpcHuman h) { _for = h; return new() { Name = "contain " + Number, Contain = true }; }
    protected bool AnyoneIn(Func<Vector3, bool> where) => NpcHuman.All.Any(h => GodotObject.IsInstanceValid(h) && !h.IsDead && InsideLocal(L(h.GlobalPosition)) && where(L(h.GlobalPosition)))
        || ScpcbD.Player.Players.All.Any(p => p.KillTimer >= 0 && InsideLocal(L(p.GlobalPosition)) && where(L(p.GlobalPosition)));
}

// ---------------------------------------------------------------- what each one takes

public sealed partial class Scp017
{
    public override void HoldIn(float t) => _failT = Mathf.Max(_failT, t);
    /// <summary>Spare lamps from the crate, into the housings that are dark: light drives it home.</summary>
    public override NpcHuman.StationJob? Recontain(NpcHuman h)
    {
        if (!_out) return null; var j = Job(h); j.Torches = true; j.Near = 1.6f; j.Step(Stand(new Vector3(-5.0f, 0, 1.6f)), 100, null, W(new Vector3(-5.6f, 0.6f, 1.4f)));
        foreach (var l in _lamps.Where(l => !l.On)) j.Step(Stand(l.At), 150, _ => { if (!l.On) { Sound("SFX\\Interact\\LeverFlip.ogg", l.At, 6); SetLamp(l, true); } return true; }, W(l.At));
        return j;
    }
}

public sealed partial class Scp019
{
    public override bool? AtLarge => _waveT >= 0 && _calm <= 0;
    public override void HoldIn(float t) => _calm = Mathf.Max(_calm, t);
    public override void BreachAgain() { _calm = 0; if (CanBreach) ForceBreach(); }
    /// <summary>The cooling back on, then the incinerator, with the cell empty of people.</summary>
    public override NpcHuman.StationJob? Recontain(NpcHuman h) => _waveT < 0 || _calm > 0 || _fire >= 0 ? null : Job(h)
        .Step(Stand(new Vector3(Width / 2 - 0.6f, 0, 2.6f)), 90, _ => { if (!_cooling) { _cooling = true; _scr.Did("COOLING RESET"); Sound("SFX\\Interact\\LeverFlip.ogg", new Vector3(Width / 2 - 0.06f, 1.4f, 2.6f), 6); UpdateCooling(); } return true; }, W(new Vector3(Width / 2, 1.4f, 2.6f)))
        .Step(Stand(new Vector3(-0.7f, 0, Wall - 1.5f)), 60, _ => { if (_fire >= 0) return true; if (AnyoneIn(p => p.Z > Wall)) return false; _scr.Did("INCINERATOR FIRED", true); _fire = 0; Sound("SFX\\General\\Hiss.ogg", VaseAt, 14, 1f); return true; }, W(new Vector3(-0.7f, 1, Wall)));
}

public sealed partial class Scp037
{
    float _callT; public int AlarmHeard;
    /// <summary>The coils failing, and something can still be done.</summary>
    public bool Failing => _started && !_burst && !(_aligned && _breaker);
    public override void OutTest() { _started = true; _coil = 55; }
    /// <summary>Under 60 % the site's guards are told (user 2027-01-01: "we should be looking into why they did not attempt to recontain it").</summary>
    void CallGuards(float ft)
    {
        if (!Failing || _coil >= 60 && !_shieldUp) { _callT = 0; return; }
        if ((_callT -= ft) > 0) return; _callT = 70 * 4;
        if (Facility.RoomAt(W(new Vector3(0, 1, 2))) is not { } here) return;
        NpcHuman.Alarm("037", here, W(new Vector3(0, 0.3f, 1.5f)));
        // and through the whole of its section, for every player in it (user 2027-01-01: "put a zone wide alarm for the inner zone it spawns in");
        // in the room itself the shield's own alarm is going by then
        AlarmHeard = 0;
        foreach (var p in ScpcbD.Player.Players.All)
        {
            if (!GodotObject.IsInstanceValid(p) || p.KillTimer < 0 || Facility.RoomAt(p.GlobalPosition) is not { } r || r.Zone != here.Zone || r.Region != here.Region || _shieldUp && p.GlobalPosition.DistanceTo(W(new Vector3(0, 1, 2))) < 20) continue;
            using (ScpcbD.Player.Players.FocusOn(p)) Sfx.Play2D(A, "SFX\\Alarm\\Alarm.ogg", 0.45f);
            AlarmHeard++;
        }
    }
    /// <summary>The breaker back on, and the coils put in phase at the console, as the procedure on the wall says.</summary>
    public override NpcHuman.StationJob? Recontain(NpcHuman h) => !Failing ? null : Job(h)
        .Step(Stand(new Vector3(-Width / 2 + 0.8f, 0, 2.2f)), 50, _ => { if (!_breaker) Breaker(); return true; }, W(new Vector3(-Width / 2, 1.5f, 2.2f)), 70 * 240)   // (the alarm can find them at the other end of the zone)
        .Step(Stand(new Vector3(-0.9f, 0, Wall - 1.6f)), 70 * 4, _ =>
        {
            if (_burst || _aligned) return true; if (Mathf.Abs(Needle) >= 0.18f) return false;   // (waits for the needle)
            _coil = 100; _aligned = true; _fluct = 0; _scr.Did("PHASE LOCKED"); Sound("SFX\\Interact\\Button.ogg", new Vector3(-0.9f, 1.12f, Wall - 0.5f), 4); UpdateReadout();
            if (Log) GD.Print("[037] coils locked in phase by the staff"); return true;
        }, W(new Vector3(-0.9f, 1.1f, Wall)));
}

public sealed partial class Scp054
{
    public override bool? AtLarge => _breached && !_melted && _state is not (State.Settled or State.Frozen);
    public override void BreachAgain()
    {
        if (_state != State.Settled) { base.BreachAgain(); return; }
        _climateOk = false; _refilled = false; _level = Mathf.Min(_level, 0.5f); _hops = 0; _state = State.Home; _grabT = 70 * 8; UpdatePanel();
    }
    /// <summary>The climate panel reset and the spring water back on; once she's back in the fountain, her chamber is shut.</summary>
    public override NpcHuman.StationJob? Recontain(NpcHuman h)
    {
        if (!_breached || _iced || _lamps || _fountainRed || _melted || _climateOk && _refilled && !_inner.Open) return null;
        var j = Job(h).Step(Stand(new Vector3(Width / 2 - 0.8f, 0, 1.2f)), 90, _ => { if (!_climateOk) { _climateOk = true; _scr.Did("CLIMATE RESET"); Sound("SFX\\Interact\\Button.ogg", new Vector3(Width / 2 - 0.1f, 1.75f, 1.2f), 5); } return true; }, W(new Vector3(Width / 2, 1.9f, 1.2f)));
        if (_state == State.Home && !_inner.Open && _level > 0.9f) return j;   // still in there, and the fountain full: cool again is all she wants, and going in would let her out
        return j.Step(Stand(new Vector3(Width / 2 - 1.9f, 0, Depth - 0.9f)), 120, _ => { if (!_refilled) { _refilled = true; Sound("SFX\\General\\Hiss.ogg", new Vector3(Width / 2 - 1.5f, 0.8f, Depth - 0.9f), 8); } return true; }, W(new Vector3(Width / 2 - 0.9f, 0.8f, Depth - 0.9f)))
        .Step(Stand(new Vector3(-1.2f, 0, LockZ - 1.1f)), 40, _ =>
        {
            if (!_inner.Open) return true; if (_state is not (State.Home or State.Settled) || AnyoneIn(p => p.Z > LockZ)) return false;
            _inner.Open = false; _scr.Did("ENCLOSURE SEALED"); if (Log) GD.Print("[054] shut in by a guard"); return true;
        }, W(new Vector3(0, 1.2f, LockZ)), 70 * 240);
    }
}

public sealed partial class Scp058
{
    Vector3 CubeHome => W(CubeAt + new Vector3(0, 0, -3.6f));
    public override bool? AtLarge => _state != State.Contained;
    public override void HoldIn(float t) => _timer = Mathf.Max(_timer, t);
    /// <summary>A cow through the airlock brings it home; while it eats, the cube and the blast door are shut on it.</summary>
    public override NpcHuman.StationJob? Recontain(NpcHuman h) => _cows <= 0 || _state is State.Contained or State.Breaking ? null : Job(h)
        .Step(Stand(new Vector3(5.2f, 0, OpsZ - 1.3f)), 120, _ => { if (_state is State.Hunting or State.Pinned && _cows > 0) { _cows--; Sound("SFX\\Door\\Airlock.ogg", new Vector3(5.6f, 1.2f, OpsZ - 0.6f), 10); _state = State.Fed; _stateT = 0; if (Log) GD.Print("[058] fed by a guard: going home"); } return true; }, W(new Vector3(5.2f, 1.2f, OpsZ)))
        .Step(Stand(new Vector3(-2.2f, 0, 3.7f)), 60, _ =>
        {
            if (_state == State.Contained) return true; if (_state != State.Fed || _beast.GlobalPosition.DistanceTo(CubeHome) > 1.6f) return false;
            _state = State.Contained; _stateT = 0; _timer = Service; _cubeDoor.RotationDegrees = Vector3.Zero; _blast.Open = false; _beast.GlobalPosition = W(CubeAt + new Vector3(0, 0.1f, 0));
            _scr.Did("CUBE SEALED"); Sound("SFX\\Door\\Airlock.ogg", CubeAt, 20); if (Log) GD.Print("[058] shut in again"); return true;
        }, W(new Vector3(-2.2f, 1, 5)), 70 * 175);
}

public sealed partial class Scp075
{
    public override bool? AtLarge => _st != St.Boxed;
    public override void HoldIn(float t) => _humidity = Mathf.Min(_humidity, 0.5f);
    public override void BreachAgain() { if (_st != St.Boxed) return; SetPower(false, false); ForceBreach(); }
    /// <summary>Desiccant from the rack, thrown till it dries out; then back into its box, and the dehumidifiers on.</summary>
    public override NpcHuman.StationJob? Recontain(NpcHuman h)
    {
        if (_st is St.Boxed or St.Carried) return null; var j = Job(h); j.Foe = _snail;
        j.Step(Stand(new Vector3(Width / 2 - 0.9f, 0, 2.5f)), 80, null, W(new Vector3(Width / 2, 1, 2.5f)));
        j.Chase(() => _st == St.Awake ? _snail.GlobalPosition : null, 4.5f, 50, n =>
        {
            if (_st != St.Awake) return true; _dryHits++; _cool = Mathf.Max(_cool, 70 * 1.5f); Sfx.Play3D(n, "SFX\\Interact\\PickItem2.ogg", 8); if (_dryHits < DryHits) return false;
            _st = St.Dormant; _snail.Visible = false; var b = ToBlitz(_g); _dormantItem = Facility.SpawnItem("SCP-075", "scp075", b.X, b.Y + 0.1f, b.Z); SayNear(n, "The pack bursts over the snail. It shrinks back into its shell and doesn't move.", 5); return true;
        });
        j.Chase(() => _st == St.Dormant && _dormantItem is { } d && GodotObject.IsInstanceValid(d) && !d.Data.Picked ? d.GlobalPosition : null, 1.1f, 40, n =>
        {
            if (_dormantItem is not { } d || !GodotObject.IsInstanceValid(d) || d.Data.Picked) return true; n.TakeIntoPack(d); _st = St.Carried; return true;
        });
        j.Step(Stand(PlinthAt + new Vector3(0, 0, -1.2f)), 80, n =>
        {
            if (_st != St.Carried || _dormantItem is not { } d || !n.Pack.Contains(d)) return true; n.Pack.Remove(d); n.PackChanged(); Facility.Items.Remove(d); d.QueueFree(); _dormantItem = null;
            _st = St.Boxed; _dryHits = 0; _humidity = Mathf.Min(_humidity, 0.5f); _snail.TopLevel = false; _snail.Position = BoxAt + new Vector3(0, 0.012f, 0); _snail.Visible = true; return true;
        }, W(BoxAt));
        j.Step(Stand(BreakerAt + new Vector3(0.8f, 0, 0)), 40, _ => { if (!_power) { SetPower(true, false); Sound("SFX\\General\\LightSwitch.ogg", BreakerAt, 4); } return true; }, W(BreakerAt));
        return j;
    }
}

public sealed partial class Scp088
{
    public override bool? AtLarge => _s is not (S.Dormant or S.Hibernating);
    public override void HoldIn(float t) { if (_s == S.Dormant) _tripAt = Mathf.Max(_tripAt, _clock + t); }
    /// <summary>The breaker back on: the cold room calls it home. No use while the wing has no power.</summary>
    public override NpcHuman.StationJob? Recontain(NpcHuman h) => _breakerOn || !DoorNode.RemoteDoorOn || _s != S.Roam ? null : Job(h)
        .Step(Stand(new Vector3(1.55f, 0, AirZ - 1f)), 90, _ => { if (!_breakerOn) { _breakerOn = true; Sound("SFX\\Interact\\LeverFlip.ogg", new Vector3(1.55f, 1.35f, AirZ - 0.3f), 6); } return true; }, W(new Vector3(1.55f, 1.35f, AirZ)));
}

public sealed partial class Scp128
{
    public override bool? AtLarge => !_home;
    /// <summary>The wedge out of the wheel, and a push.</summary>
    public override NpcHuman.StationJob? Recontain(NpcHuman h) => _home ? null : Job(h)
        .Step(Stand(WheelAt + new Vector3(0, 0, -1.7f)), 240, _ =>
        {
            if (_home) return true; if (_jam) { _jam = false; _pull = -1; _wedge.Position = WheelAt with { Y = 0.03f } + new Vector3(1.3f, 0, -0.9f); _wedge.RotationDegrees = new Vector3(0, 40, 0); Sound("SFX\\General\\BodyFall.ogg", WheelAt, 10); _scr.Did("WHEEL CLEARED"); }
            _rpm = Mathf.Max(_rpm, 160); Sound(AnnexMesh.AssetPath("wheel128.wav"), WheelAt, 14, 0.8f); if (_homeT <= 0) _homeT = 60; return true;
        }, W(WheelAt));
}

public sealed partial class Scp140
{
    public override bool? AtLarge => _stage >= 3 && !Sealed;
    public override void HoldIn(float t) { if (Sealed) _seal = Mathf.Max(_seal, t / 70); }
    public override void BreachAgain() { if (Sealed) _seal = 0.01f; }
    /// <summary>The case shut over the book. (Its warriors can be shot, and guards do.)</summary>
    public override NpcHuman.StationJob? Recontain(NpcHuman h) => _stage < 3 || Sealed ? null : Job(h)
        .Step(Stand(Book + new Vector3(0, 0, -1.5f)), 180, _ => { if (!Sealed) { _seal = 150; Sound("SFX\\Door\\DoorClose1.ogg", Book + Vector3.Up, 10); if (Log) GD.Print("[140] sealed by a guard"); } return true; }, W(Book + Vector3.Up));
}

public sealed partial class Scp149
{
    public override bool? AtLarge => _sw.Any(s => s.On);
    public override void HoldIn(float t) { if (_tape > 0) _tape = Mathf.Max(_tape, t / 70); }
    /// <summary>Insect spray from the bench till there's none of it in the air, then fresh tape on the box.</summary>
    public override NpcHuman.StationJob? Recontain(NpcHuman h)
    {
        if (_gas >= 0 || !_sw.Any(s => s.On)) return null; var j = Job(h); Swarm? Near(Vector3 p) => _sw.Where(s => s.On).MinBy(s => s.At.DistanceSquaredTo(p)); j.Foes = n => _sw.Any(s => s.N == n);
        j.Step(Stand(new Vector3(Width / 2 - 1f, 0, 1.1f)), 80, null, W(new Vector3(Width / 2, 0.9f, 1.1f)));
        j.Chase(() => Near(h.GlobalPosition)?.At, 3f, 25, n => { if (Near(n.GlobalPosition) is not { } s) return true; Sfx.Play3D(n, "SFX\\General\\Hiss.ogg", 8); Hit(s, 2, (s.At - n.GlobalPosition).Normalized()); return !_sw.Any(x => x.On); });
        j.Step(Stand(Box + new Vector3(0.6f, 0, -1.4f)), 120, _ => { if (_tape <= 0) { _tape = 240; _tapeN.Visible = true; Sound("SFX\\Interact\\PickItem0.ogg", Box + Vector3.Up, 6); } return true; }, W(Box + Vector3.Up));
        return j;
    }
}

public sealed partial class Scp160
{
    public override bool? AtLarge => _out;
    public override void HoldIn(float t) { if (!_out) { _feed = Mathf.Max(_feed, t / 70); _hungry = false; } }
    /// <summary>The feeding chute filled: food brings it home, and its door shuts behind it.</summary>
    public override NpcHuman.StationJob? Recontain(NpcHuman h) => !_out || _baited > 0 || _st >= St.Down ? null : Job(h)
        .Step(Stand(Chute + new Vector3(-0.6f, 0, 0)), 110, _ => { if (_baited <= 0) { _baited = 60; _feed = 210; Fx("feed"); Sound("SFX\\Interact\\LeverFlip.ogg", Chute + Vector3.Up, 10); } return true; }, W(Chute + Vector3.Up));
}

public sealed partial class Scp165
{
    public override bool? AtLarge => _st is St.Loose or St.Return;
    /// <summary>The fence's reset held down.</summary>
    public override NpcHuman.StationJob? Recontain(NpcHuman h) => _st != St.Loose ? null : Job(h)
        .Step(Stand(Con + new Vector3(0, 0, -0.9f)), 120, _ => { if (_st == St.Loose) { _st = St.Return; _fence = 1; Sound("SFX\\Interact\\LeverFlip.ogg", Con + Vector3.Up, 10); if (Log) GD.Print("[165] fence back on (guard)"); } return true; }, W(Con + Vector3.Up));
}

public sealed partial class Scp183
{
    public override bool? AtLarge => _out;
    public override void HoldIn(float t) => _breachT = Mathf.Max(_breachT, t / 70);
}
