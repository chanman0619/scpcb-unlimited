using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using ScpcbD.Game;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-038's copies of people, kept (user 2026-12-24): whoever grew out of the tree is in the save, where they were, with what
/// they carried, still in your group or not, and as far gone as they were. And a copy of D-9341 saves and reloads like the
/// original: now and then, when it joins you and when told to, it remembers where it is; killed, it's back there a few seconds
/// later. Fermenting is the end of it either way.
/// </summary>
public sealed partial class Scp038
{
    sealed class Kept
    {
        public NpcSaves.NpcSave? Me, Save;
        public string Name = "", Skin = "", Num = "";
        public int Kind; public bool OfPlayer; public float T, Grow = -1;
    }
    static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    NpcSaves.NpcSave? _meSave;       // where D-9341's copy goes back to
    float _meSaveT, _meDeadT; bool _meJoined;
    readonly List<ulong> _meReloads = new();
    const int SaveEvery = 70 * 45, ReloadAfter = 70 * 4;

    void HookCopy()
    {
        if (_me is not { CopyOfPlayer: true } me) return;
        me.CopySaves = () => { if (me.CopyCalm) { CopySave(); SayNear(me, "Your copy shuts its eyes for a second, as if counting. It'll remember this place.", 5); } else SayNear(me, "\"Not now. Not here.\"", 3); };
    }

    void CopySave() { if (_me == null) return; _meSave = NpcSaves.PersonOut(_me); _meSaveT = SaveEvery; GD.Print($"[038] D-9341's copy saves at {_me.GlobalPosition:0.0}"); }

    /// <summary>Is it up and about? D-9341's copy, killed, reloads; anyone else's is gone (and the tree can grow another).</summary>
    bool CopyLives(float ft)
    {
        bool here = GodotObject.IsInstanceValid(_me);
        if (here && !_me!.IsDead && (!_me.Vanished || _me.PdState > 0))
        {
            _meDeadT = 0;
            if (_me.CopyOfPlayer)
            {
                if (_me.InParty != _meJoined) { _meJoined = _me.InParty; _meSaveT = 0; }
                if ((_meSaveT -= ft) <= 0) { if (_me.CopyCalm) CopySave(); else _meSaveT = 70 * 2; }
            }
            return true;
        }
        if (!_meOfPlayer || _meSave is not { } s) { _me = null; return false; }
        if ((_meDeadT += ft) < ReloadAfter) return false;
        _meDeadT = 0;
        ulong now = Engine.GetPhysicsFrames();
        _meReloads.RemoveAll(t => now - t > 70 * 60);
        if (_meReloads.Count >= 3) { GD.Print("[038] a bad save: D-9341's copy stays dead"); _me = null; _meSave = null; return false; }
        _meReloads.Add(now);
        if (here)
        {
            var body = _me!.GlobalPosition;
            SayNear(_me, "The body stutters, like a skipped frame, and isn't there any more.", 5);
            NpcSaves.PersonIn(_me, s, null);
            _me.BackOnFeet();
            // what fell out of its hands when it died, if nobody has it
            foreach (var id in s.Pack ?? new())
                if (Facility.Items.Find(i => i.Data.Id == id) is { } it && !it.Data.Picked && it.GlobalPosition.DistanceTo(body) < 3) _me.Stash(it);
            _me.KeyLevel = NpcHuman.BestCard(_me.Pack);
        }
        else { _me = Body(s, null); _me.BackOnFeet(); }
        SayNear(_me, "Your copy is standing there, patting itself down. \"Okay. Not that way, then.\"", 5);
        GD.Print($"[038] D-9341's copy reloads at {_me.GlobalPosition:0.0} ({_meT / 70:0}s left in it)");
        return true;
    }

    NpcHuman Body(NpcSaves.NpcSave s, IReadOnlyDictionary<int, ItemNode>? items)
    {
        var n = Human(_meKind, Trunk, 0, _meName + "?");
        if (_meSkin != "") n.Reskin(_meSkin);
        NpcSaves.PersonIn(n, s, items);
        n.DNumber = _meNum;
        if (s.Name != "" && !s.Name.Contains('@')) n.Name = s.Name;
        _me = n; _meJoined = n.InParty;
        HookCopy();
        return n;
    }

    public override void SaveLive(Dictionary<string, string> into)
    {
        if (_me == null && _meGrow < 0) return;
        bool body = _meGrow < 0 && GodotObject.IsInstanceValid(_me);
        into["Annex038.me"] = JsonSerializer.Serialize(new Kept
        {
            Me = body ? NpcSaves.PersonOut(_me!) : null, Save = _meSave, Name = _meName, Skin = _meSkin, Num = _meNum, Kind = (int)_meKind, OfPlayer = _meOfPlayer, T = _meT, Grow = _meGrow,
        }, Json);
    }

    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items)
    {
        if (!from.TryGetValue("Annex038.me", out var j) || JsonSerializer.Deserialize<Kept>(j, Json) is not { } k) return;
        _meName = k.Name; _meSkin = k.Skin; _meNum = k.Num; _meKind = (NpcHuman.Kind)k.Kind; _meOfPlayer = k.OfPlayer; _meT = k.T; _meSave = k.Save; _meSaveT = SaveEvery;
        if (k.Grow >= 0) { _meGrow = k.Grow; return; }   // it goes on growing
        if ((k.Me ?? k.Save) is not { } s) return;
        Body(s, items);
        GD.Print($"[038] load: {_me!.DisplayName} back at {_me.GlobalPosition:0.0}, party {_me.InParty}, carrying {_me.Pack.Count}, {_meT / 70:0}s left");
    }

    // ---------------------------------------------------------------- tests

    float _ctT = -1; string _ct = ""; int _ctStep;
    bool CopyTest(string arg)
    {
        if (arg is not ("copy" or "copyd" or "copystate" or "copyout")) return false;
        _ct = arg; _ctT = 0; _ctStep = 0;
        if (arg == "copystate") return true;   // after a load: only the log
        Player.Teleport(W(new Vector3(0, 0.1f, 3f)), Mathf.DegToRad(RootYawDeg));
        GrowMe(arg != "copyd" ? null : Human(NpcHuman.Kind.ClassD, new Vector3(3.5f, 0, 9), 0, "D-5555")); _meGrow = 20;
        return true;
    }

    void CopyTestTick(float ft)
    {
        if (_ctT < 0) return;
        float t = (_ctT += ft) / 70;
        void St(string s) => GD.Print($"[st] 038 {_ct} t{t:0} {s}");
        bool At(int step, float s) { if (_ctStep != step || t < s) return false; _ctStep++; return true; }
        bool ok = GodotObject.IsInstanceValid(_me);
        if ((int)t != (int)(t - ft / 70)) St(ok ? $"{_me!.DisplayName} at {L(_me.GlobalPosition):0.0} {_me.GlobalPosition.DistanceTo(Player.GlobalPosition):0.0} m {_me.BrainState} party {_me.InParty} crouch {_me.Crouching} frame {_me.Frame:0} pack [{string.Join(",", _me.Pack.Select(i => i.Data.TempName))}] left {_meT / 70:0} | you {PlayerLocal:0.0}" : "no copy");
        if (!ok || _ct == "copystate") return;
        if (_ctStep == 6) Player.Crouch = true;
        if (At(0, 2)) { St($"asked to join: talk {_me!.Autonomous}"); _me.JoinParty(); }
        if (_ct == "copyout")
        {   // out of the greenhouse by the door, with a card and without: you 9 m along the corridor
            if (At(1, 4)) { _me!.Stash(Item("Level 3 Key Card", "key3", PlayerLocal + Vector3.Up)); Player.Teleport(W(new Vector3(4, 0.1f, -2.2f)), 0); }
            if (At(2, 24)) St($"came out to you: {_me!.GlobalPosition.DistanceTo(Player.GlobalPosition) < 4 && L(_me.GlobalPosition).Z < 0}");
            return;
        }
        if (At(1, 4)) { foreach (var (n, k) in new[] { ("First Aid Kit", "firstaid"), ("Level 3 Key Card", "key3") }) _me!.Stash(Item(n, k, PlayerLocal + Vector3.Up)); if (_ct == "copyd") _me!.KeyLevel = 3; }
        if (At(2, 5)) Player.Teleport(W(new Vector3(2.5f, 0.1f, 9)), 0);
        if (At(3, 10)) { St($"followed in the room: {_me!.GlobalPosition.DistanceTo(Player.GlobalPosition) < 4}"); Player.Teleport(W(new Vector3(0, 0.1f, -1.6f)), 0); }
        if (At(4, 24)) St($"followed through the door: {_me!.GlobalPosition.DistanceTo(Player.GlobalPosition) < 4}");
        if (_ct == "copyd") { if (At(5, 25)) { _me!.Hurt(500); } if (At(6, 32)) St($"dead for good: {_me == null || _me.IsDead}, tree free: {_me == null}"); return; }
        if (At(5, 25)) { Player.Crouch = true; }
        if (At(6, 26)) St($"crouches with you: {_me!.Crouching}");
        if (At(7, 27)) { Player.Crouch = false; _me!.Health = 45; _me.Fear = 0; }
        if (At(8, 35)) { St($"dressed its wounds: {_me!.Health > 90 && !_me.Pack.Any(i => i.Data.TempName == "firstaid")}"); CopySave(); var g = Item("P90", "p90", new Vector3(0.8f, 0.3f, -1.4f)); g.Data.State = 30; g.Visible = true; _me.TestFetch(g); }
        if (At(9, 41)) { St($"picked up what it was told to: {_me!.HasGun}"); CopySave(); _me.WarpTo(W(new Vector3(0, 0.1f, 3))); }
        if (At(10, 42)) { _me!.Hurt(500); St($"killed: {_me.IsDead}"); }
        if (At(11, 50)) St($"reloaded: {!_me!.IsDead && _me.Health > 90 && _me.InParty}, gun back {_me.HasGun}, {_me.GlobalPosition.DistanceTo(Player.GlobalPosition):0.0} m off");
    }
}
