using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Godot;
using ScpcbD.Game;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

// SCPs that get out of their cells and what a save keeps of them (user 2026-12-27: "fix any scp that returns to its
// chamber after a breach and a reload"): where it is, which way it faces, what it was at. A save from before this has no
// "Annex{number}.live": those SCPs leave their cells again, as they did (Annex.LoadState).
// Each one's OutTest is for the check (--outall --loadchain=1 --lcat=N, Annex.OutReport).

/// <summary>Reading and writing that state: fields joined by ';', the things in a list by '|'.</summary>
static class Live
{
    static readonly CultureInfo Ci = CultureInfo.InvariantCulture;
    static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    public static string Key(string number) => $"Annex{number}.live";

    static string One(object? v) => v switch
    {
        null => "", bool b => b ? "1" : "0", float f => f.ToString("0.###", Ci), Vector3 p => string.Create(Ci, $"{p.X:0.###},{p.Y:0.###},{p.Z:0.###}"),
        string s => Uri.EscapeDataString(s), Enum e => e.ToString(), _ => Convert.ToString(v, Ci) ?? "",
    };
    public static string Of(params object?[] v) => string.Join(";", v.Select(One));
    public static string List<T>(IEnumerable<T> of, Func<T, string> one) => string.Join("|", of.Select(one));

    public readonly struct Got
    {
        readonly string[] _f;
        public Got(string s) => _f = s.Split(';');
        public int Count => _f?.Length ?? 0;
        public float F(int i) => float.Parse(_f[i], Ci);
        public int I(int i) => (int)F(i);
        public bool B(int i) => _f[i] == "1";
        public string S(int i) => Uri.UnescapeDataString(_f[i]);
        public Vector3 V(int i) { var p = _f[i].Split(','); return new Vector3(float.Parse(p[0], Ci), float.Parse(p[1], Ci), float.Parse(p[2], Ci)); }
        public T E<T>(int i) where T : struct, Enum => Enum.TryParse<T>(_f[i], out var e) ? e : default;
    }
    public static bool In(Dictionary<string, string> from, string number, int count, out Got g, string part = "")
    {
        g = default;
        if (!from.TryGetValue(Key(number) + part, out var s)) return false;
        g = new Got(s);
        return g.Count >= count;
    }
    public static IEnumerable<Got> Each(Dictionary<string, string> from, string number, string part) =>
        from.TryGetValue(Key(number) + part, out var s) ? s.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(x => new Got(x)) : Enumerable.Empty<Got>();

    // ---- people

    public static bool Here(NpcHuman? n) => n != null && GodotObject.IsInstanceValid(n) && !n.IsQueuedForDeletion() && !n.Vanished;
    public static string Person(NpcHuman? n) => Here(n) ? JsonSerializer.Serialize(NpcSaves.PersonOut(n!), Json) : "";
    public static NpcSaves.NpcSave? Person(string? s) => string.IsNullOrEmpty(s) ? null : JsonSerializer.Deserialize<NpcSaves.NpcSave>(s, Json);

    /// <summary>That record back on the body the module made; no record (they were gone when it was saved): the body goes.
    /// False when the save says nothing of them.</summary>
    public static bool Back(AnnexModule m, Dictionary<string, string> from, string part, ref NpcHuman? n, IReadOnlyDictionary<int, ItemNode> items)
    {
        if (!from.TryGetValue(Key(m.Number) + part, out var s) || !Here(n)) return false;
        if (Person(s) is { } p) { NpcSaves.PersonIn(n!, p, items); m.A.KeptByScp.Add(n!); return true; }
        foreach (var it in n!.Pack.ToList()) if (GodotObject.IsInstanceValid(it)) m.A.Facility.RemoveItem(it);
        m.A.Humans.Remove(n); n.QueueFree(); n = null;
        return true;
    }

    // ---- doors, by their place in the facility's list (the map is made again from its seed)

    public static string Doors(Annex a, IEnumerable<DoorNode> doors) => string.Join(",", doors.Select(d => a.Facility.Doors.IndexOf(d)).Where(i => i >= 0));
    public static IEnumerable<DoorNode> Doors(Annex a, string s) => s.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => int.Parse(x, Ci)).Where(i => i < a.Facility.Doors.Count).Select(i => a.Facility.Doors[i]);
    public static void Face(Node3D n, float yaw) => n.GlobalRotation = new Vector3(0, yaw, 0);
}

public sealed partial class Scp017
{
    public override void SaveLive(Dictionary<string, string> into) =>
        into[Live.Key(Number)] = Live.Of(_started, _failT, string.Concat(_lamps.Select(l => l.On ? '1' : '0')), _out, _roam, _pos, _g);
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, Number, 7, out var g)) return;
        _started = g.B(0); _failT = g.F(1); var on = g.S(2);
        for (int i = 0; i < _lamps.Count && i < on.Length; i++) if (_lamps[i].On != (on[i] == '1')) SetLamp(_lamps[i], on[i] == '1');
        _out = g.B(3); _roam = g.B(4); _pos = g.V(5); _g = g.V(6); _walk.Path.Clear();
        if (_roam) _shadow.GlobalPosition = _g; else _shadow.Position = _out ? _pos : Cage;
    }
}

public sealed partial class Scp018
{
    // (at rest it's an item, which the save has: without this the load threw a second ball)
    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key(Number)] = Live.Of(_ball != null, _p, _v, _seen, _windowBroken);
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, Number, 5, out var g)) return;
        if (g.B(4) && !_windowBroken) { _windowBroken = true; _pane.QueueFree(); }
        _seen = g.B(3);
        if (!g.B(0)) { _ball?.QueueFree(); _ball = null; return; }
        if (_ball == null) Launch(g.V(1), g.V(2));
        _p = g.V(1); _v = g.V(2); _ball!.Position = _p;
    }
    public override void OutTest() { Launch(new Vector3(0, 1.5f, -2.5f), new Vector3(9, -1, 1.5f)); _seen = true; }
}

public sealed partial class Scp019
{
    public override void SaveLive(Dictionary<string, string> into)
    {
        into[Live.Key(Number)] = Live.Of(_batch, _waveT, _calm, _temp, _cooling);
        into[Live.Key(Number) + ".pack"] = Live.List(_critters.Where(c => GodotObject.IsInstanceValid(c) && !c.Dead), c => Live.Of(c.Out, c.Out ? c.G : c.P, c.GlobalRotation.Y, c.Life, c.Hp, c.Ghost, c.Slot));
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, Number, 5, out var g)) return;
        _batch = g.I(0); _waveT = g.F(1); _calm = g.F(2); _temp = g.F(3); _cooling = g.B(4);
        foreach (var q in Live.Each(from, Number, ".pack"))
        {
            Spawn(); var c = _critters[^1];
            c.Out = q.B(0); c.Vel = Vector3.Zero; c.Life = q.F(3); c.Hp = q.F(4); c.Ghost = q.B(5); c.Slot = q.F(6);
            float a = c.Ghost ? 0.3f : 1f; c.Mat.AlbedoColor = c.Mat.AlbedoColor with { A = a }; c.Bone.AlbedoColor = c.Bone.AlbedoColor with { A = a };
            if (c.Out) { c.G = q.V(1); c.GlobalPosition = c.G; } else { c.P = q.V(1); c.Position = c.P; }
            c.Rotation = new Vector3(0, q.F(2) - (c.GetParent<Node3D>().GlobalRotation.Y), 0); c.Scale = c.Scale;
        }
    }
    public override void OutTest() { Wave(4); foreach (var c in _critters) { c.Out = true; c.G = W(new Vector3(0, 0, -2.5f)) + new Vector3(Mathf.Sin(c.Slot), 0, Mathf.Cos(c.Slot)) * 0.8f; } }
}

public sealed partial class Scp022
{
    // those already out of their drawers; the next drawer when it was due
    public override void SaveLive(Dictionary<string, string> into)
    {
        into[Live.Key(Number)] = Live.Of(_started, _nextT, _burnt);
        into[Live.Key(Number) + ".up"] = Live.List(_walkers.Where(w => !w.Burned && Live.Here(w.N) && !w.N.IsDead), w => Live.Of(w.Life, w.Out, w.N.Skin, Live.Person(w.N)));
    }
    public override void LoadLive(Dictionary<string, string> from) { if (Live.In(from, Number, 3, out var g)) { _started = g.B(0); _nextT = g.F(1); _burnt = g.I(2); } }
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items)
    {
        foreach (var g in Live.Each(from, Number, ".up"))
        {
            if (Live.Person(g.S(3)) is not { } p) continue;
            var n = Human(NpcHuman.Kind.ClassD, Vector3.Zero, 0, "SCP-022-1");
            n.ChangeTexture(1); if (g.S(2) != "") n.Reskin(g.S(2));
            Up(n); NpcSaves.PersonIn(n, p, items);
            _walkers.Add(new Walker { N = n, Life = g.F(0), Out = g.B(1) });
            if (!g.B(1)) LeadOut(n);   // still in its room: it goes on out by the vault door
        }
    }
    public override void OutTest()
    {
        var n = Human(NpcHuman.Kind.ClassD, new Vector3(0, 0, -2), 0, "SCP-022-1");
        n.ChangeTexture(1); n.Reskin("corpse022_1.jpg"); n.Undying = true; n.Aggression = 0;
        Release(n);
    }
}

public sealed partial class Scp023
{
    public override void SaveLive(Dictionary<string, string> into)
    {
        into[Live.Key(Number)] = Live.Of(_started, _riseT, _loose, _dog.GlobalPosition, _dog.GlobalRotation.Y, _at?.Index ?? -1, _prev?.Index ?? -1, _from, _to, _travel, _len, _restT, _moving, _lie); SaveBurnt(into);
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        LoadBurnt(from);
        if (!Live.In(from, Number, 14, out var g)) return;
        _started = g.B(0); _riseT = g.F(1);
        if (!g.B(2)) return;
        if (!_loose) Loose(true);
        ScpcbD.Sim.Map.RoomInstance? Room(int i) => i < 0 ? null : Facility.Layout.Rooms.FirstOrDefault(r => r.Index == i);
        _at = Room(g.I(5)); _prev = Room(g.I(6)); _from = g.V(7); _to = g.V(8); _travel = g.F(9); _len = g.F(10); _restT = g.F(11); _moving = g.B(12); _lie = g.F(13);
        _dog.GlobalPosition = g.V(3); Live.Face(_dog, g.F(4));
    }
}

public sealed partial class Scp027
{
    NpcHuman? _own;   // SCP-027-02, whoever has the swarm now

    public override void SaveLive(Dictionary<string, string> into)
    {
        bool roam = _roam != null && GodotObject.IsInstanceValid(_roam), host = _host != null && Live.Here(_host);
        string who = _playerHost ? "player" : host ? _host == _own ? "own" : "other" : roam ? "roam" : "none";
        into[Live.Key(Number)] = Live.Of(_open, who, host ? _host!.GlobalPosition : roam ? _roam!.GlobalPosition : _deadAt, host ? _host!.DisplayName : "", _koT, _transferT);
        into[Live.Key(Number) + ".own"] = Live.Person(_own);
    }
    public override void LoadLive(Dictionary<string, string> from) { if (Live.In(from, Number, 6, out var g)) { if (g.B(0) && !_open) OpenCell(); _koT = g.F(4); _transferT = g.F(5); } }
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items)
    {
        if (!Live.In(from, Number, 6, out var g)) return;
        var who = g.S(1); var at = g.V(2);
        if (who != "own") { if (_host != null) DropSwarm(); _host = null; }   // before its body can go
        Live.Back(this, from, ".own", ref _own, items);
        if (who == "own") { if (_own == null) DropSwarm(); _host = _own; }
        else if (who == "roam") StartRoam(at);
        else if (who is "other" or "none") _deadAt = at;
        if (who != "other") return;
        var name = g.S(3);
        var h = NpcHuman.All.Where(n => GodotObject.IsInstanceValid(n) && !n.IsDead && (n.DisplayName == name || NpcHuman.MadeUp(name) || name.Contains("_ ")) && n.GlobalPosition.DistanceTo(at) < 3).OrderBy(n => n.GlobalPosition.DistanceTo(at)).FirstOrDefault();
        if (h != null) { _host = h; AttachSwarm(h); _route.Clear(); } else StartRoam(at);   // (nobody there now: it goes looking)
    }
    void DropSwarm() { _swarmNode?.QueueFree(); _swarmNode = null; _hostBuzz?.QueueFree(); _hostBuzz = null; }
}

public sealed partial class Scp039
{
    public override void SaveLive(Dictionary<string, string> into)
    {
        into[Live.Key(Number)] = Live.Of(Live.Doors(A, _pried));
        into[Live.Key(Number) + ".troop"] = Live.List(_troop, m => Live.Of(m.Mode, m.G, m.Yaw, m.Hp, m.T, m.Goal, m.Out, m.Loot is { } l && GodotObject.IsInstanceValid(l) ? l.Data.Id : -1, m.FixWhat, m.FixDoor != null ? Facility.Doors.IndexOf(m.FixDoor) : -1));
        into[Live.Key(Number) + ".a"] = Live.Person(_blind);
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, Number, 1, out var g)) return;
        _pried.Clear(); foreach (var d in Live.Doors(A, g.S(0))) _pried.Add(d);
        int i = 0;
        foreach (var q in Live.Each(from, Number, ".troop"))
        {
            if (i >= _troop.Count) break;
            var m = _troop[i++];
            m.Mode = q.E<Mode>(0); m.G = q.V(1); m.Yaw = q.F(2); m.Hp = q.F(3); m.T = q.F(4); m.Goal = q.V(5); m.Out = q.F(6); m.FixWhat = q.S(8);
            m.FixDoor = q.I(9) is >= 0 and var di && di < Facility.Doors.Count ? Facility.Doors[di] : null;
            m.Walk.Path.Clear(); m.Node.GlobalPosition = m.G;
            if (m.Mode == Mode.Dead) m.Body.CollisionLayer = 0;
        }
    }
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items)
    {
        int i = 0;
        foreach (var q in Live.Each(from, Number, ".troop")) { if (i >= _troop.Count) break; _troop[i++].Loot = items.TryGetValue(q.I(7), out var it) ? it : null; }
        NpcHuman? b = _blind;
        Live.Back(this, from, ".a", ref b, items);
    }
    public override void OutTest() { foreach (var m in _troop.Where(x => x.Mode != Mode.Dead)) { m.G = W(new Vector3(0, 0, -2.5f)) + new Vector3(m.Phase * 0.1f, 0, 0); m.Mode = Mode.Idle; m.T = 0; } }
}

public sealed partial class Scp053
{
    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key(Number)] = Live.Of(_loose, _girl.GlobalPosition, _girl.GlobalRotation.Y, _goal, _idle);
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, Number, 5, out var g)) return;
        _loose = g.B(0); if (_loose) _inner.Open = true;
        _girl.GlobalPosition = g.V(1); Live.Face(_girl, g.F(2)); _goal = g.V(3); _idle = g.F(4); _walk.Path.Clear();
    }
}

public sealed partial class Scp054
{
    void SaveOut(Dictionary<string, string> into)
    {
        // half way through a climb or a hold: as if just done with it
        var st = _state switch { State.Climbing => _climbOut ? State.Walking : State.Home, State.Drowning => State.Walking, State.Grabbing => _grabWalking ? State.Walking : State.Waiting, _ => _state };
        into[Live.Key(Number)] = Live.Of(_breached, _climateOk, _refilled, _heat, _level, st, _state == State.Climbing ? _climbTo : _pos, _nymph.GlobalRotation.Y, _wet, _pool, _hops, _state == State.Grabbing ? 70 * 20f : _grabT, _openT);
        into[Live.Key(Number) + ".pools"] = Live.List(_pools, p => Live.Of(p.at));
    }
    /// <summary>Her place and the puddles; what SCP-009 did to her (LoadLive) goes over it.</summary>
    void LoadOut(Dictionary<string, string> from)
    {
        if (!Live.In(from, Number, 13, out var g)) return;
        _breached = g.B(0); _climateOk = g.B(1); _refilled = g.B(2); _heat = g.F(3); _level = g.F(4);
        int seed = 540; foreach (var p in Live.Each(from, Number, ".pools")) AddPool(p.V(0), seed++);
        _state = g.E<State>(5); _pos = g.V(6); _wet = g.F(8); _pool = g.I(9); _hops = g.I(10); _grabT = g.F(11); _openT = g.F(12);
        if (_state == State.Walking) { _nymph.GlobalPosition = _pos; Live.Face(_nymph, g.F(7)); _nymph.Visible = true; _rise = 1; _nymphBody.Scale = Vector3.One; Pose(0, 0, 0); }
        else if (_state is State.Waiting or State.Travelling) { _rise = 0; _nymph.Visible = false; if (_pool >= 0 && _pool < _pools.Count) _nymph.GlobalPosition = _pools[_pool].at; }
    }
}

public sealed partial class Scp056
{
    public override void SaveLive(Dictionary<string, string> into)
    {
        if (!_loose) return;
        into[Live.Key(Number)] = Live.Of(Live.Here(_walker) ? _walker!.Role : HumanRole.None, _groupT, _swapT);
        into[Live.Key(Number) + ".as"] = Live.Person(_walker);
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, Number, 3, out _)) return;
        _loose = true; _breachT = 0; _suiteDoor.Open = true;
        if (_fig != null) { _fig.QueueFree(); _fig = null; }
        _body.CollisionLayer = 0;
    }
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items)
    {
        if (!Live.In(from, Number, 3, out var g) || Live.Person(from.GetValueOrDefault(Live.Key(Number) + ".as")) is not { } p) return;
        var role = g.E<HumanRole>(0);
        Spawn(new Vector3(p.Pos[0], p.Pos[1], p.Pos[2]), role == HumanRole.None ? HumanRole.ClassD : role, new List<ItemNode>());
        if (_walker != null) NpcSaves.PersonIn(_walker, p, items);
        _groupT = g.F(1); _swapT = g.F(2);
    }
}

public sealed partial class Scp058
{
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items) { if (from.TryGetValue("Annex058.doors", out var d)) Burn.Again(Live.Doors(A, d)); }
}

public sealed partial class Scp059
{
    public override void SaveLive(Dictionary<string, string> into)
    {
        if (!_breached) return;
        into[Live.Key(Number)] = Live.Of(_spreadT);
        into[Live.Key(Number) + ".on"] = Live.List(_patches, p => Live.Of(p.at));
        into[Live.Key(Number) + ".who"] = Live.List(_hosts.Where(h => GodotObject.IsInstanceValid(h) && !h.IsDead), h => Live.Of(h.DisplayName, h.GlobalPosition));
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, Number, 1, out var g)) return;
        if (!_breached) Breach(true);
        _spreadT = g.F(0);
        foreach (var p in Live.Each(from, Number, ".on")) AddPatch(p.V(0));
    }
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items)
    {
        foreach (var w in Live.Each(from, Number, ".who"))
        {
            var (name, at) = (w.S(0), w.V(1));
            var h = NpcHuman.All.Where(n => GodotObject.IsInstanceValid(n) && !n.IsDead && !_hosts.Contains(n) && (n.DisplayName == name || NpcHuman.MadeUp(name) || name.Contains("_ ")) && n.GlobalPosition.DistanceTo(at) < 3).OrderBy(n => n.GlobalPosition.DistanceTo(at)).FirstOrDefault();
            if (h != null) Infect(h, true);
        }
    }
}

public sealed partial class Scp060
{
    public override void SaveLive(Dictionary<string, string> into) =>
        into[Live.Key(Number)] = Live.Of(_state, _stateT, _skel.GlobalPosition, _skel.GlobalRotation.Y, _damage, _hits, _slow, _playerHelped, _regrowT, _saplingDead, Live.Doors(A, Burn.Melted));
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, Number, 11, out var g)) return;
        _saplingDead = g.B(9);
        switch (g.E<State>(0))
        {
            case State.Burning: Ignite("it was burning when the game was saved"); _stateT = g.F(1); break;
            case State.Loose: case State.Strangling:
                Rise(true);
                _skel.GlobalPosition = _lastTrail = g.V(2); Live.Face(_skel, g.F(3));
                _damage = g.F(4); _hits = g.I(5); _slow = g.F(6); _playerHelped = g.B(7);
                _glow.LightEnergy = 1.4f * (1 - 0.7f * Mathf.Clamp(_damage / Takes, 0, 1));
                break;
            case State.Dust: _state = State.Dust; _regrowT = g.F(8); _log.Visible = false; _skel.Visible = false; break;
        }
    }
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items) { if (Live.In(from, Number, 11, out var g)) Burn.Again(Live.Doors(A, g.S(10))); }   // (the doors are back by now)
    public override void OutTest() { if (_state == State.Dormant) Rise(); }
}

public sealed partial class Scp065
{
    public override void SaveLive(Dictionary<string, string> into) { if (_crawler != null) into[Live.Key(Number)] = Live.Of(_crawler.Position, _crawler.Rotation.Y); }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (_crawler != null || !Live.In(from, Number, 2, out var g)) return;
        MakeCrawler(g.V(0)); _crawler!.Rotation = new Vector3(0, g.F(1), 0);
    }
    public override void OutTest() { if (_crawler == null) { _vaultDoor.Open = true; MakeCrawler(new Vector3(0, 0, -2.5f)); } }
}

public sealed partial class Scp069
{
    public override void SaveLive(Dictionary<string, string> into)
    {
        into[Live.Key(Number)] = Live.Of(_who, _kind, _identities, _released, _secondUsed, _gone, _errandDone, _idT, _errandAt, _waitRespawn, _wasParty, _scp != null && Live.Here(_scp) ? _scp.Skin : "");
        into[Live.Key(Number) + ".body"] = Live.Person(_scp);
    }
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items)
    {
        if (!Live.In(from, Number, 12, out var g)) return;
        var (was, wasKind) = (_who, _kind);
        _who = g.S(0); _kind = g.E<NpcHuman.Kind>(1); _identities = g.I(2); _released = g.B(3); _secondUsed = g.B(4); _gone = g.B(5); _errandDone = g.B(6); _idT = g.F(7); _errandAt = g.F(8); _waitRespawn = g.F(9); _wasParty = g.B(10);
        // somebody else by now: that body in place of the agent's
        if ((_who != was || _kind != wasKind) && Live.Here(_scp))
        {
            foreach (var it in _scp!.Pack.ToList()) if (GodotObject.IsInstanceValid(it)) Facility.RemoveItem(it);
            A.Humans.Remove(_scp); _scp.QueueFree();
            _scp = Human(_kind, Vector3.Zero, 0, _who);
            if (g.S(11) != "") _scp.Reskin(g.S(11));
            Setup(_scp);
        }
        if (Live.Back(this, from, ".body", ref _scp, items) && _scp != null && _scp.InParty) _scp.Release();   // (made sitting at its table)
    }
    public override void OutTest() { if (_scp != null) { Join(); _scp.WarpTo(Player.GlobalPosition + new Vector3(0.5f, 0, 0.5f)); } }
}

public sealed partial class Scp070
{
    void SaveOut(Dictionary<string, string> into) =>
        into[Live.Key(Number)] = Live.Of(_st, _t, _clock, _sleepUntil, _body.GlobalPosition, _body.GlobalRotation.Y, _fly, _flyT, _alt, _spread, _travelled, _ateTray, _pinT, _pinTotal);
    /// <summary>Where he'd got to; what SCP-068 took of him (LoadLive) goes over it.</summary>
    void LoadOut(Dictionary<string, string> from)
    {
        if (!Live.In(from, Number, 14, out var g)) return;
        var st = g.E<St>(0);
        _t = g.F(1); _clock = g.F(2); _sleepUntil = g.F(3);
        if (st is St.Sedated or St.Fallen) return;
        _st = st;
        if (st == St.Stirring) return;   // still coming off the rack
        _fly = g.E<Fly>(6); _flyT = g.F(7); _alt = g.F(8); _spread = g.F(9); _travelled = g.F(10); _ateTray = g.B(11); _pinT = g.F(12); _pinTotal = g.F(13);
        _cellChains.Visible = false;
        _body.Reparent(A, true);
        _body.GlobalPosition = _lastPos = g.V(4); Live.Face(_body, g.F(5));
        float y = Mathf.Lerp(0, FlyY, Mathf.SmoothStep(0, 1, _alt));
        PoseBody(0, y); _hit.Position = new Vector3(0, y, 0);
        if (st == St.Dead) _fig.Breathe = 0;
    }
}

public sealed partial class Scp073
{
    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key(Number)] = Live.Person(_cain);
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items) => Live.Back(this, from, "", ref _cain, items);
}

public sealed partial class Scp074
{
    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key(Number)] = Live.Of(_loose, _g, _goal, _goalT, _louse.GlobalRotation.Y, _sick != null && GodotObject.IsInstanceValid(_sick) && _sick.IsDead);
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, Number, 6, out var g)) return;
        if (g.B(0))
        {
            if (!_loose) Escape();
            _g = g.V(1); _goal = g.V(2); _goalT = g.F(3); _walk.Path.Clear();
            _louse.GlobalPosition = _g; Live.Face(_louse, g.F(4)); _block.GlobalPosition = _g; _block.GlobalRotation = _louse.GlobalRotation;
        }
        // Dr. Iwu, if they have already hatched: he sat there alive again, and never burst
        if (g.B(5) && _sick != null && GodotObject.IsInstanceValid(_sick)) { if (_bulge != null) { _bulge.QueueFree(); _bulge = null; } _wrigglers.Clear(); _sick.IsDead = true; _sick.State = 98; _sick.SetFrame(381); }
    }
}

public sealed partial class Scp075
{
    public override void SaveLive(Dictionary<string, string> into) =>
        into[Live.Key(Number)] = Live.Of(_st, _st == St.Awake ? _leap >= 0 ? _leapTo : _g : Vector3.Zero, _snail.GlobalRotation.Y, _humidity, _power, _dryHits, Live.Doors(A, _eaten), _dormantItem != null && GodotObject.IsInstanceValid(_dormantItem) ? _dormantItem.Data.Id : -1);
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, Number, 8, out var g)) return;
        _humidity = g.F(3); if (g.B(4) != _power) SetPower(g.B(4), false);
        _st = g.E<St>(0); _dryHits = g.F(5);
        if (_st == St.Awake) { _g = g.V(1); _snail.TopLevel = true; _snail.GlobalPosition = _g; Live.Face(_snail, g.F(2)); _walk.Path.Clear(); }
        else if (_st != St.Boxed) _snail.Visible = false;
    }
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items)
    {
        if (!Live.In(from, Number, 8, out var g)) return;
        if (items.TryGetValue(g.I(7), out var it)) _dormantItem = it;
        foreach (var d in Live.Doors(A, g.S(6))) { _eaten.Add(d); d.Wreck(); d.SetLeafMaterial(AnnexMesh.Solid(new Color(0.32f, 0.33f, 0.2f), 0.9f, 0.3f)); }
    }
}

public sealed partial class Scp080
{
    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key(Number)] = Live.Of(_g, _form.GlobalRotation.Y, _goal, _goalT, _fed);
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, Number, 5, out var g)) return;
        _g = g.V(0); _form.GlobalPosition = _g; Live.Face(_form, g.F(1)); _goal = g.V(2); _goalT = g.F(3); _fed = g.F(4); _walk.Path.Clear();
    }
    public override void OutTest() { _g = W(new Vector3(0, 0, -2.5f)); _goal = _g; _goalT = 70 * 600; _form.GlobalPosition = _g; }
}

public sealed partial class Scp082
{
    public override void SaveLive(Dictionary<string, string> into)
    {
        into[Live.Key(Number)] = Live.Of(_s, _hp, _t, _calmT, _angryT, _releaseT, _hatName);
        into[Live.Key(Number) + ".him"] = Live.Person(_f);
    }
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items)
    {
        if (!Live.In(from, Number, 7, out var g)) return;
        var s = g.E<S>(0);
        _s = s is S.Throne or S.Follow or S.Hostile ? s : S.Roam;   // (dining, watching the television, a grab: from the start again)
        _hp = g.F(1); _t = g.F(2); _calmT = g.F(3); _angryT = g.F(4); _releaseT = g.F(5); _goal = null; _prey = null;
        if (g.S(6) != _hatName) Wear(g.S(6));
        Live.Back(this, from, ".him", ref _f, items);
    }
    public override void OutTest() => Release("the check");
}

public sealed partial class Scp098
{
    public override void SaveLive(Dictionary<string, string> into)
    {
        into[Live.Key(Number)] = Live.Of(_loose, _packs.Where(p => !p.Loose).Sum(p => p.Alive));
        into[Live.Key(Number) + ".packs"] = Live.List(_packs.Where(p => p.Loose && p.Alive > 0), p => Live.Of(p.Mode, p.T, p.Home, string.Join("/", p.Crabs.Where(c => !c.Dead && GodotObject.IsInstanceValid(c.N)).Select(c => Live.Of(c.N.GlobalPosition)))));
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, Number, 2, out var g)) return;
        _loose = g.I(0);
        // the two in the nests, or as many as are left of them
        foreach (var p in _packs.Where(p => !p.Loose).ToList())
        {
            while (p.Crabs.Count > g.I(1)) { p.Crabs[^1].Dead = true; p.Crabs[^1].N.QueueFree(); p.Crabs.RemoveAt(p.Crabs.Count - 1); }
            if (p.Crabs.Count == 0) _packs.Remove(p);
        }
        foreach (var q in Live.Each(from, Number, ".packs"))
        {
            var mode = q.E<Mode>(0);
            var p = new Pack { Mode = mode == Mode.Hunt ? Mode.Lurk : mode, T = q.F(1), Home = q.V(2), Loose = true, SoundT = 70 };
            foreach (var c in q.S(3).Split('/', StringSplitOptions.RemoveEmptyEntries)) AddCrab(p, new Live.Got(c).V(0));
            if (p.Crabs.Count > 0) _packs.Add(p);
        }
    }
    public override void OutTest()
    {
        var p = new Pack { Mode = Mode.Stay, Home = W(new Vector3(0, 0.05f, -2.5f)), Loose = true, T = 70 * 200 };
        for (int i = 0; i < 3; i++) AddCrab(p, p.Home + new Vector3(i * 0.4f, 0, 0));
        _packs.Add(p); _loose -= 3;
    }
}

public sealed partial class Scp129
{
    void SavePatients(Dictionary<string, string> into)
    {
        float T(NpcHuman? p) => p != null && _sick.TryGetValue(p, out var c) ? c.T : -1;
        into[Live.Key(Number)] = Live.Of(T(_p1), T(_p2));
        into[Live.Key(Number) + ".1"] = Live.Person(_p1); into[Live.Key(Number) + ".2"] = Live.Person(_p2);
    }
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items)
    {
        if (!Live.In(from, Number, 2, out var g)) return;
        void One(ref NpcHuman? p, string part, float t)
        {
            var was = p; if (was == null) return;
            if (t >= 0 && _sick.TryGetValue(was, out var c)) c.T = t; else _sick.Remove(was);   // cured, or gone
            Live.Back(this, from, part, ref p, items);
            if (p == null) _sick.Remove(was);
        }
        One(ref _p1, ".1", g.F(0)); One(ref _p2, ".2", g.F(1));
    }
}

public sealed partial class Scp140
{
    void SaveMen(Dictionary<string, string> into) => into[Live.Key(Number)] = Live.List(_men.Where(m => m.Out && !m.Down && !(m.Held && m.N.GlobalPosition.Y < Root.GlobalPosition.Y - 4)), m => m.Save());
    void LoadMen(Dictionary<string, string> from) { foreach (var g in Live.Each(from, Number, "")) if (g.I(0) < _men.Count) _men[g.I(0)].Back(g); }
    public override void OutTest() { if (_men.Count > 0) _men[0].Rise(W(new Vector3(0, 0, -2.5f))); }
}
