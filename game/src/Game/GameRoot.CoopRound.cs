using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Net;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game;

/// <summary>Test (--netround=cage|plug|items|ntf|remote, host and joiner; user 2026-12-22 "test all of this in multiplayer"):
/// v0.19.2's changes with a joined player as the one they happen to. The host drives: it moves the joiner about and hands
/// them things; the joiner aims and clicks as its own machine would, and both log what they have.</summary>
public partial class GameRoot
{
    static readonly string? RoundArg = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netround="))?[11..];
    int _crT = -1; NpcMtf? _crUnit; Vector3 _crAt, _crDir; DoorNode? _crDoor; ItemNode? _crItem; readonly HashSet<string> _crKeep = new();
    static void Cr(string s) => GD.Print("[round] " + s);
    static Vector3 CrB(Vector3 g) => new(g.X / Units.BlitzToMeters, g.Y / Units.BlitzToMeters, -g.Z / Units.BlitzToMeters);

    /// <summary>Puts the joiner somewhere, looking at a point (their machine is told: EvMoved).</summary>
    static void CrPut(PlayerController pc, Vector3 at, Vector3 look)
    { var d = look - at; pc.Teleport(at, Mathf.Atan2(-d.X, -d.Z)); }

    ItemNode CrGive(PlayerController pc, string name, string temp)
    {
        using var __ = Players.FocusOn(pc);
        var b = CrB(pc.GlobalPosition); var it = _facility.SpawnItem(name, temp, b.X, b.Y, b.Z); pc.Inv!.PickItem(it); return it;
    }

    void CoopRoundHost()
    {
        if (RoundArg == null) return;
        var rem = _remotes.Values.FirstOrDefault(x => x.Pc is { Inv: not null });
        if (rem?.Pc is not { } pc) return;
        if (_crT < 0 && CoopNet.I?.Members.Any(m => m.Peer == rem.Peer && m.InGame) == true && _frames > 200) { _crT = 0; Cr("start"); }
        if (_crT < 0) return;
        // by the game's clock (70 a second), not by drawn frames: the two machines draw at their own rates
        ulong now = Engine.GetPhysicsFrames(); if (_crAtTick == 0) _crAtTick = now - 1;
        for (; _crAtTick < now; _crAtTick++) RoundStep(pc);
    }
    ulong _crAtTick, _cjAtTick;

    void RoundStep(PlayerController pc)
    {
        int t = _crT++;
        if (t == 0 && RoundArg != "items") PlayerController.GodMode = true;
        switch (RoundArg)
        {
            case "cage": CrCage(t, pc); break;
            case "plug": CrPlug(t, pc); break;
            case "items": CrItems(t, pc); break;
            case "ntf": CrNtf(t, pc); break;
            case "r125": Cr125(t, pc); break;
            case "remote": CrRemote(t, pc); break;
            case "world": CrWorld(t, pc); break;
            case "walk":
                if (t % 105 == 0 && NetNpcs().FirstOrDefault(n => n.Name == "SCP-105") is NpcHuman ir)
                {
                    var o = ir.GlobalPosition; var h = GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(o, o + Vector3.Down * 4, 1));
                    Cr($"105 t {t} at {o:0.0} floor {(h.Count > 0 ? (o.Y - ((Vector3)h["position"]).Y).ToString("0.0") + " below" : "NONE")} onfloor {ir.IsOnFloor()} layer {ir.CollisionLayer} state {ir.State} route {string.Join(" ", ir.TestRoute.Take(3).Select(q => q.ToString("0.0")))}");
                }
                break;
            case "save":
                if (t == 300) { CrSaveState("host"); }
                if (t == 340) Cr("done");
                break;
        }
    }

    void CrCage(int t, PlayerController pc)
    {
        if (Scp173 is not { } s) { if (t == 1) Cr("no 173"); return; }
        if (t == 60)
        {
            // where both are now: Omega-7 and SCP-105, against the joiner's own log
            foreach (var n in NetNpcs().Where(n => n is NpcMtf || n.Name.ToString().Contains("105") || n == ScpcbD.Annex.AnnexOmega7.Iris)) Cr($"host has {n.Name} at {n.GlobalPosition:0.0}");
            foreach (var m in NpcMtf.All.ToList()) m.QueueFree();
            var hall = _facility.Layout.Rooms.First(x => x.Y == 0 && x.Template.Name == "room2_2");   // a plain hall, nobody about
            var from = Units.FromBlitz(hall.X, 0.1f, hall.Z); var eye = from + Vector3.Up * 0.8f; float far = 0;
            for (int i = 0; i < 16; i++)
            {
                var dir = new Vector3(Mathf.Sin(i * Mathf.Tau / 16), 0, Mathf.Cos(i * Mathf.Tau / 16));
                var h = GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(eye, eye + dir * 8, 1 | DoorNode.DoorLayer));
                float d = h.Count == 0 ? 8 : ((Vector3)h["position"]).DistanceTo(eye); if (d > far) { far = d; _crDir = dir; }
            }
            _crAt = from; var cage = from + _crDir * 2.5f;
            s.Visible = true; s.PlaceAt(CrB(cage + Vector3.Up * 0.3f)); s.Idle = 2; s.Target = null;
            _crUnit = _events.SpawnMtf(CrB(cage + Vector3.Up * 0.4f)); _crUnit.Idle = 1e6f;
            CrPut(pc, from, from - _crDir);   // guarded, nobody looking
            var st = _facility.FindRoom("start"); if (st != null) _player.Teleport(Units.FromBlitz(st.X, 0.4f, st.Z), 0);   // the host is far away
        }
        if (_crUnit != null && IsInstanceValid(_crUnit) && t < 500) _crUnit.Idle = 1e6f;
        if (t == 480) { Cr($"guarded, unwatched 6 s: caged {s.Caged}"); CrPut(pc, _crAt, _crAt + _crDir); }
        if (t == 520) _crUnit!.TakeBullet(9999);
        if (t == 1000) { Cr($"no guard, the joiner watching 7 s: caged {s.Caged}, loose {s.CageLoose:0} ticks (their blinks)"); CrPut(pc, _crAt, _crAt - _crDir); }
        if (t > 1000 && t < 1500 && !s.Caged && _crKeep.Add("out")) { Cr($"unwatched: out after {(t - 1000) / 70f:0.0} s"); s.Idle = 3; }
        if (t > 1000 && t % 70 == 0 && s.Caged) Cr($"  t {t}: loose {s.CageLoose:0}, joiner {pc.GlobalPosition.DistanceTo(s.GlobalPosition):0.0} m, host {_player.GlobalPosition.DistanceTo(s.GlobalPosition):0} m, units {NpcMtf.All.Count(m => !m.IsDead)}");
        if (t == 1500) { if (!_crKeep.Contains("out")) Cr("unwatched 7 s: STILL IN"); }
        if (t == 1600) { Cr("done"); }
    }

    // SCP-125 to 135: the joiner sticks an SCP-133 dot on a wall, fires SCP-127, pets SCP-131, throws an SCP-132 (--annex on both)
    static readonly (string num, string item, string temp, Vector3 stand, Vector3 aim)[] Steps125 =
    {
        ("133", "SCP-133", "holes133", new(-2.0f, 0, 2.4f), new(-9, 1.5f, 2.4f)), ("127", "SCP-127", "gun127", new(-0.6f, 0, 4.7f), new(-3.3f, 1.9f, 6.6f)),
        ("131", "", "", new(-0.4f, 0, 3.7f), new(-0.62f, 0.15f, 4.7f)), ("132", "SCP-132", "desert132a", new(0, 0, 1.5f), new(-0.2f, 1.6f, 9)),
    };
    ScpcbD.Annex.AnnexModule? Mod125(string n) => (GetNodeOrNull("Annex") as ScpcbD.Annex.Annex)?.Modules.Find(m => m.Number == n);
    void Cr125(int t, PlayerController pc)
    {
        int k = (t - 60) / 560, u = (t - 60) % 560; if (t < 60 || k >= Steps125.Length) { if (t == 60 + 560 * Steps125.Length) Cr("r125 end"); return; }
        var s = Steps125[k]; if (Mod125(s.num) is not { } m) { if (u == 0) Cr("no module " + s.num); return; }
        if (u == 0)
        {
            (m as ScpcbD.Annex.Scp131)?.Park(); pc.Inv!.SelectedItem = null; CrPut(pc, m.W(s.stand) + Vector3.Up * 0.05f, m.W(s.aim));
            if (s.temp != "") { var it = CrGive(pc, s.item, s.temp); pc.Inv.SelectedItem = it; if (s.temp == "gun127") it.Data.State = 60; if (s.temp == "holes133") it.Data.State = 5; }
        }
        if (u is 20 or 160 or 310 or 540) Cr($"{s.num} at {u}: {m.Describe()} | joiner's item {pc.Inv!.SelectedItem?.Data.TempName ?? "-"} state {pc.Inv.SelectedItem?.Data.State:0} msg \"{pc.Inv.SelectedItem?.Data.Name}\"");
    }
    int _c125; string _c125Was = "";
    void Cr125Joiner(int t, System.Action<Vector3> aim)
    {
        foreach (var s in Steps125)
        {
            if (Mod125(s.num) is not { } m || m.W(s.stand).DistanceTo(_player.GlobalPosition with { Y = m.W(s.stand).Y }) > 0.8f) continue;
            if (_c125Was != s.num) { _c125Was = s.num; _c125 = 0; }
            aim(m.W(s.aim)); _c125++;
            if (_c125 is 150 or 300) { _sendButtons |= 3; Cr($"joiner clicks in {s.num}, holding {_inventory.SelectedItem?.Data.TempName ?? "-"}"); }
            if (_c125 is 156 or 330) _sendButtons &= ~1;
            if (_c125 == 450) Cr($"joiner's room {s.num}: nodes in A {GetNode("Annex").GetChildCount()} holes {FindNamed(GetNode("Annex"), "Hole133")}, the host's ends here to look through {ScpcbD.Game.Events.EventPropSync.Roots.Count(r => r.HasMeta("thick"))}, live {ScpcbD.Annex.AnnexHoleView.LastLive}");
        }
    }
    static int FindNamed(Node n, string part) { int c = n.Name.ToString().Contains(part) ? 1 : 0; foreach (var ch in n.GetChildren()) c += FindNamed(ch, part); return c; }

    void CrPlug(int t, PlayerController pc)
    {
        var plug = ScpcbD.Annex.AnnexScp079.PlugState;
        if (t == 60)
        {
            Cr($"plug there {plug.there} at {plug.at:0.00}, {ScpcbD.Annex.AnnexScp079.Describe()}");
            DoorNode.RemoteDoorOn = false;
            // beside it, on the side with room
            for (int i = 0; i < 12; i++)
            {
                var dir = new Vector3(Mathf.Sin(i * Mathf.Tau / 12), 0, Mathf.Cos(i * Mathf.Tau / 12)); var at = plug.at + dir * 0.5f;
                if (GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(plug.at + Vector3.Up * 0.5f, at + dir * 0.35f + Vector3.Up * 0.5f, 1)).Count > 0) continue;
                CrPut(pc, at + Vector3.Up * 0.05f, plug.at); break;
            }
        }
        if (t == 300) Cr($"after the joiner's click: {ScpcbD.Annex.AnnexScp079.Describe()}");   // the joiner clicks at about 200
        if (t == 420)
        {
            var gate = _facility.Layout.Rooms.First(r => r.Template.Name == "gateaentrance"); _crDoor = _facility.DoorFor(gate.RoomDoors[1]);
            var card = CrGive(pc, "Level 5 Key Card", "key5"); pc.Inv!.SelectedItem = card;
            CrAtDoor(pc, _crDoor!); pc.Room = gate;
            Cr($"at the gate: open {_crDoor!.Open} locked {_crDoor.Locked} remote control {DoorNode.RemoteDoorOn}");
        }
        if (t == 640) { Cr($"remote control off, pressed: open {_crDoor!.Open} locked {_crDoor.Locked}, message \"{Messages.Text}\""); DoorNode.RemoteDoorOn = true; }
        if (t is > 640 and < 1100) DoorNode.RemoteDoorOn = true;
        if (t == 700) { _crItem = CrGive(pc, "P90", "p90"); pc.Inv!.SelectedItem = _crItem; }
        if (t == 840) { Cr($"remote control on, a gun in hand, pressed: open {_crDoor!.Open}, button in reach {pc.Act!.ClosestDoor == _crDoor}"); pc.Inv!.SelectedItem = pc.Inv.Slots.First(x => x?.Data.TempName == "key5"); }
        if (t == 960) pc.Inv!.SelectedItem = pc.Inv.Slots.First(x => x?.Data.TempName == "key5");
        if (t == 1100) { Cr($"remote control on, card in hand, pressed: open {_crDoor!.Open} locked {_crDoor.Locked}"); }
        if (t == 1200) Cr("done");
    }

    void CrAtDoor(PlayerController pc, DoorNode d)
    {
        // the button on the hall's side: the one a player can stand at
        for (int i = 0; i < 2; i++)
        {
            if (d.ButtonPicks[i] is not { } bp) continue;
            var b = bp.GlobalPosition;
            for (int k = 0; k < 16; k++)
            {
                var dir = new Vector3(Mathf.Sin(k * Mathf.Tau / 16), 0, Mathf.Cos(k * Mathf.Tau / 16)); var at = (b + dir * 0.8f) with { Y = d.GlobalPosition.Y + 0.05f };
                if (GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(at + Vector3.Up * 1.4f, at + Vector3.Down * 0.6f, 1)).Count == 0) continue;
                if (!Interaction.CanPick(GetWorld3D().DirectSpaceState, at + Vector3.Up * 1.5f, bp, pc.GetRid(), d.Data.ButtonYaw[i])) continue;
                CrPut(pc, at, b); return;
            }
        }
        Cr("no place to stand at that button");
    }

    void CrItems(int t, PlayerController pc)
    {
        if (_crReloaded)   // the save, loaded again: what each of them has
        {
            if (t == 200) { Cr($"after the reload: host [{string.Join(", ", _inventory.Slots.Where(s => s != null).Select(s => $"{s!.Data.TempName}:{s.Data.State:0.0}"))}], joiner [{string.Join(", ", pc.Inv!.Slots.Where(s => s != null).Select(s => $"{s!.Data.TempName}:{s.Data.State:0.0}"))}]"); Cr("done"); }
            return;
        }
        if (t == 60)
        {
            CrGive(pc, "Medical Bag", "medbag"); CrGive(pc, "Ariel's Tincture", "tincture030");
            var nav = CrGive(pc, "S-NAV 300 Navigator", "nav"); nav.Data.State = 37; var rad = CrGive(pc, "Radio Transceiver", "radio"); rad.Data.State = 41;
            var hn = CrGive(_player, "S-NAV 300 Navigator", "nav"); hn.Data.State = 29;
            pc.Injuries = 1.5f;
            Cr($"joiner given [{string.Join(", ", pc.Inv!.Slots.Where(s => s != null).Select(s => s!.Data.TempName + ":" + s.Data.State))}], injuries {pc.Injuries:0.00}");
        }
        if (t is 260 or 420) Cr($"t {t}: joiner carries [{string.Join(", ", pc.Inv!.Slots.Where(s => s != null).Select(s => s!.Data.TempName + (s.Data.InvSlots > 0 ? "[" + string.Join(",", s.Data.SecondInv.Where(c => c != null).Select(c => c!.TempName)) + "]" : "")))}], injuries {pc.Injuries:0.00}, holding {pc.Inv.SelectedItem?.Data.TempName ?? "-"}");
        if (t == 440) { Cr(_events.Scp049 is { } d49 && IsInstanceValid(d49) ? "049: " + d49.TestCoop(pc) : "049: not on this map"); }
        if (t == 520)
        {
            // decontamination gas: under the first vent
            if (_events.FirstVent() is { } v) { pc.Teleport(v, 0); Cr("joiner under a gas vent"); } else Cr("no gas vent yet");
        }
        if (t == 1200) { Cr($"gas: joiner's eyes {pc.EyeIrritation:0}, host's {_player.EyeIrritation:0}"); var st = _facility.FindRoom("start")!; pc.Teleport(Units.FromBlitz(st.X, 0.4f, st.Z), 0); }
        if (t == 1300 && !_crReloaded) { GameSettings.LaunchName = "nettest-items"; SaveGame(); Cr("saved as nettest-items, loading it again"); }
        if (t == 1340 && !_crReloaded) { _crReloaded = true; QuickLoad(); }
    }
    static bool _crReloaded;

    void CrNtf(int t, PlayerController pc)
    {
        var l = _facility.Layout;
        RoomIn(2, out var ez); RoomIn(1, out var hcz); RoomIn(0, out var lcz);
        void RoomIn(int type, out ScpcbD.Sim.Map.RoomInstance? r) => r = l.Rooms.FirstOrDefault(x => x.Region >= 0 && x.Region < l.Regions.Count && l.Regions[x.Region].Type == type
            && l.Regions[x.Region].Kind == ScpcbD.Sim.Map.MapGenerator.KindNormal && x.Y == 0 && x.Template.Name is "room2" or "room2_2" or "room2_3" or "room2z3" or "room2z3_2" or "room2tunnel2" or "room2c" or "room2_4" or "room3" or "room4" or "room3z2" or "room3z3" or "room4z3" or "room2pipes" or "room4pipes" && x.Region >= 0 && l.Regions[x.Region].Type == type);
        void Put(PlayerController p, ScpcbD.Sim.Map.RoomInstance? r) { if (r == null) return; p.Teleport(Units.FromBlitz(r.X, 0.35f, r.Z), 0); }
        if (t == 60) { WorldState.MtfTimer = 0; Put(_player, lcz); Put(pc, hcz); Cr($"host in LCZ {lcz?.Template.Name}, joiner in HCZ {hcz?.Template.Name}; units {NpcMtf.All.Count}"); }
        if (t == 700) { Cr($"9 s later: timer {WorldState.MtfTimer}, units {NpcMtf.All.Count}"); Put(pc, ez); Cr($"joiner into EZ {ez?.Template.Name}"); }
        if (t == 1100) { Cr($"6 s later: timer {WorldState.MtfTimer}, units {NpcMtf.All.Count}"); Cr("done"); }
    }

    void CrRemote(int t, PlayerController pc)
    {
        var m = ScpcbD.Annex.Annex.Current?.Modules.OfType<ScpcbD.Annex.Scp010>().FirstOrDefault();
        if (m == null) { if (t == 1) Cr("no SCP-010 on this map"); return; }
        if (t == 60)
        {
            // open floor in the chamber, no door button in reach
            var at = Enumerable.Range(0, 40).Select(i => m.W(new Vector3(-4 + i % 8, 0.05f, 3 + i / 8))).OrderByDescending(q => _facility.Doors.Min(d => d.GlobalPosition.DistanceTo(q))).First();
            CrPut(pc, at, at + (m.W(new Vector3(0, 0, 5)) - at) with { Y = 0 } + Vector3.Forward * 0.01f);
        }
        if (t == 100) { using (Players.FocusOn(pc)) Cr($"remote given: {m.NetTestRemote() != null}; {m.NetTestState}"); }
        if (t is 215 or 260 or 300 or 460 or 520) Cr($"t {t}: {m.NetTestState}");
        if (t == 540) Cr("done");
    }

    // ---------------------------------------------------------------- the joiner

    int _cjT = -1; bool _cjCage, _cjPlug; string _cjMsg = "", _cjInv = "";

    void CoopRoundJoiner()
    {
        if (RoundArg == null || !_announced) return;
        ulong now = Engine.GetPhysicsFrames(); if (_cjAtTick == 0) _cjAtTick = now - 1;
        for (; _cjAtTick < now; _cjAtTick++) RoundJoinerStep();
    }

    void RoundJoinerStep()
    {
        int t = ++_cjT;
        if (Messages.Text != _cjMsg) { _cjMsg = Messages.Text; if (_cjMsg != "") Cr($"joiner reads \"{_cjMsg}\""); }
        void Aim(Vector3 p) { var d = p - _player.Camera.GlobalPosition; _player.YawDeg = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)); _player.PitchDeg = -Mathf.RadToDeg(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length())); }
        if (RoundArg == "cage")
        {
            var s = _puppets.Values.OfType<Npc173>().FirstOrDefault();
            if (t == 5 && s != null) foreach (var n in _puppets.Values.Where(n => n is NpcMtf || n.Name.ToString().Contains("105"))) Cr($"joiner has {n.Name} at {n.GlobalPosition:0.0} visible {n.Visible}");
            if (s != null && s.CageShown != _cjCage) { _cjCage = s.CageShown; Cr($"joiner sees the cage: {_cjCage} (173 {s.GlobalPosition.DistanceTo(_player.GlobalPosition):0.0} m away)"); }
            if (t == 700 && CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netroundshot=")) is { } sh) { GetViewport().GetTexture().GetImage()?.SavePng(sh[15..]); Cr("picture saved"); }
        }
        if (RoundArg == "plug")
        {
            var p = ScpcbD.Annex.AnnexScp079.PlugState;
            if (t == 5) Cr($"joiner's plug there {p.there} at {p.at:0.00}, {ScpcbD.Annex.AnnexScp079.Describe()}");
            if (p.there && p.pull > 80 != _cjPlug) { _cjPlug = p.pull > 80; Cr($"joiner sees the plug out: {_cjPlug}"); }
            if (p.there && p.at.DistanceTo(_player.GlobalPosition) < 2.5f && p.pull < 0) { Aim(p.at + Vector3.Up * 0.3f); if (_crClick++ == 60) { _sendButtons |= 3; Cr("joiner clicks the plug"); } }
            // at the gate: the button in sight, a press every 1.5 s
            var gate = _facility.Layout.Rooms.First(r => r.Template.Name == "gateaentrance"); var d = _facility.DoorFor(gate.RoomDoors[1])!;
            var near = d.ButtonPicks.Where(b => b != null).OrderBy(b => b!.GlobalPosition.DistanceTo(_player.GlobalPosition)).First()!;
            if (near.GlobalPosition.DistanceTo(_player.GlobalPosition) < 2.2f)
            {
                Aim(near.GlobalPosition);
                if (!d.Open && _inventory.SelectedItem != null && ++_crGate % 60 == 0) { _sendButtons |= 3; Cr($"joiner presses the gate button (hand icon {_interaction.ClosestDoor == d}, holding {_inventory.SelectedItem?.Data.TempName ?? "-"}, gate here open {d.Open} locked {d.Locked})"); }
                if (d.Open && _crKeep.Add("gate")) Cr("joiner sees the gate open");
            }
        }
        if (RoundArg == "save" && t == 300) CrSaveState("joiner");
        if (RoundArg == "world" && t == 240) CrWorldState("joiner");
        if (RoundArg == "walk") CrWalkSeen(t);
        if (RoundArg == "r125") Cr125Joiner(t, Aim);
        if (RoundArg == "items")
        {
            string inv = string.Join(", ", _inventory.Slots.Where(s => s != null).Select(s => $"{s!.Data.TempName}:{s.Data.State:0}"));
            if (inv != _cjInv) { _cjInv = inv; Cr($"joiner's pockets [{inv}]"); }
            int bag = System.Array.FindIndex(_inventory.Slots, s => s?.Data.TempName == "medbag"), tin = System.Array.FindIndex(_inventory.Slots, s => s?.Data.TempName == "tincture030");
            if (bag >= 0 && tin >= 0 && _crClick == 0) _crClick = t;
            if (_crClick > 0 && t == _crClick + 60 && tin >= 0) { Inventory.NetAct?.Invoke(new PlayerAct(PlayerActKind.Combine, tin, bag)); Cr("joiner puts the tincture in the bag"); }
            if (_crClick > 0 && t == _crClick + 200 && bag >= 0)
            {
                int k = System.Array.FindIndex(_inventory.Slots[bag]!.Data.SecondInv, c => c?.TempName == "tincture030");
                Inventory.NetAct?.Invoke(new PlayerAct(PlayerActKind.BoxSelect, bag, k)); Cr($"joiner uses it from the bag (pocket {k})");
            }
        }
        if (RoundArg == "remote" && _inventory.SelectedItem?.Data.TempName == "scp010remote")
        {
            _player.PitchDeg = 30; int c = _crClick++;
            if (c is 100 or 260 or 272) { _sendButtons |= 3; Cr($"joiner clicks (c {c})"); }
            if (c is 103 or 262 or 275) _sendButtons &= ~1;
            if (c == 170) { Cr($"joiner's screen: a menu open {ScpcbD.Annex.Annex.Current?.Ui.DialogOpen}"); ScpcbD.Annex.Annex.Current?.Ui.CloseDialog(); }
            if (c == 340) Cr($"joiner's screen after the double-click: a menu open {ScpcbD.Annex.Annex.Current?.Ui.DialogOpen}");
        }
    }
    int _crClick, _crGate;

    /// <summary>--floorprobe=x,z;x,z...: every surface under each point (downwards from 6 m), and which room it's in.</summary>
    void FloorProbe(string arg)
    {
        var sp = GetWorld3D().DirectSpaceState;
        foreach (var t in arg.Split(';'))
        {
            var v = t.Split(',').Select(q => float.Parse(q, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var hits = new List<string>(); float y = 6;
            for (int i = 0; i < 12 && y > -8; i++)
            {
                var h = sp.IntersectRay(Ray.Q(new Vector3(v[0], y, v[1]), new Vector3(v[0], -8, v[1]), 1)); if (h.Count == 0) break;
                var at = (Vector3)h["position"]; hits.Add($"{at.Y:0.00}{(((Vector3)h["normal"]).Y > 0.5f ? "" : "~")} {((Node)h["collider"]).GetParent()?.Name}"); y = at.Y - 0.02f;
            }
            var b = CrB(new Vector3(v[0], 0, v[1])); var r = _facility.Layout.Rooms.Where(q => Mathf.Abs(q.X - b.X) < 4 && Mathf.Abs(q.Z - b.Z) < 4).Select(q => q.Template.Name);
            GD.Print($"floorprobe {t} in [{string.Join(",", r)}]: {string.Join(" | ", hits)}");
        }
    }

    readonly Dictionary<ulong, int> _airFor = new(); readonly HashSet<ulong> _airSaid = new(); int _airSeen;
    /// <summary>--aircheck[=N]: once a second, everyone with no floor within 1.6 m under their middle; said once they've hung
    /// (or fallen) there 3 s. Quits after N seconds with the count.</summary>
    void AirCheck(string arg)
    {
        if (_frames < 140 || _frames % 70 != 0) return;
        var sp = GetWorld3D().DirectSpaceState;
        foreach (var n in NetNpcs())
        {
            if (n is not (NpcHuman or NpcMtf) || !n.Visible || n.GlobalPosition.Y < -20 && n.GlobalPosition.Y > -21) continue;
            var o = n.GlobalPosition; ulong id = n.GetInstanceId();
            if (sp.IntersectRay(Ray.Q(o, o + Vector3.Down * 1.6f, 1)).Count > 0) { _airFor.Remove(id); continue; }
            int f = _airFor[id] = _airFor.GetValueOrDefault(id) + 1;
            if (f == 3) _airSeen++;
            if (f == 3 && _airSaid.Add(id) || f % 60 == 0) GD.Print($"aircheck {_frames / 70} s: {n.Name} at {o:0.0} in {_facility.RoomAt(o)?.Template.Name ?? "-"}, {f} s, onfloor {((CharacterBody3D)n).IsOnFloor()}, {o.DistanceTo(_player.GlobalPosition):0} m from the player");
        }
        if (arg != "" && _frames >= int.Parse(arg) * 70) { GD.Print($"aircheck: {_airSeen} times someone hung in the air, {_airFor.Count(x => x.Value >= 3)} still, of {NetNpcs().Count}"); FastExit.Quit(GetTree()); }
    }

    readonly Dictionary<string, int> _crHeard = new();
    /// <summary>Joiner: a sound came from the host's game (those v0.19.2 is about: said once each).</summary>
    void RoundHeard(string path)
    {
        string p = path.Replace('\\', '/');
        _crHeard[p] = _crHeard.GetValueOrDefault(p) + 1;
        if (_crHeard[p] == 1 && (p.Contains("/079/") || p.Contains("Cough") || p.Contains("173") || p.Contains("Blackout") || p.Contains("DoorSparks") || p.Contains("MTF/Ann"))) Cr($"joiner hears {p}");
    }

    /// <summary>The same on both machines? The map, every lever and where it is, every item lying about, and the shape of
    /// SCP-079's room and the server room (rays down and sideways over a grid).</summary>
    void CrWorldState(string who)
    {
        static int H(int h, float v) => unchecked(h * 31 + Mathf.RoundToInt(v * 20));
        int lay = 17; foreach (var r in _facility.Layout.Rooms) { lay = H(lay, r.X); lay = H(lay, r.Z); lay = H(lay, r.Angle); foreach (char c in r.Template.Name) lay = unchecked(lay * 31 + c); }
        int lev = 17; foreach (var l in _facility.Levers.Where(IsInstanceValid)) { lev = H(lev, l.GlobalPosition.X); lev = H(lev, l.GlobalPosition.Y); lev = H(lev, l.GlobalPosition.Z); }
        var items = _facility.Items.Where(i => IsInstanceValid(i) && i.Visible && !i.Data.Picked).ToList();
        Cr($"{who}: map {lay:x} levers {_facility.Levers.Count} at {lev:x} on {_facility.Levers.Count(l => IsInstanceValid(l) && l.On)}; items {items.Count}: "
            + string.Join(" ", new[] { "bandolier", "key5", "tincture030", "nav", "paper" }.Select(k => $"{k} {items.Count(i => i.Data.TempName == k)} at {items.Where(i => i.Data.TempName == k).Sum(i => i.GlobalPosition.X + i.GlobalPosition.Z):0}")));
        var sp = GetWorld3D().DirectSpaceState;
        foreach (string name in new[] { "room079", "room3servers2" })
        {
            if (_facility.Layout.Rooms.FirstOrDefault(r => r.Template.Name == name) is not { } room) { Cr($"{who}: no {name}"); continue; }
            var xf = Room079Annex.Placement(room); int hit = 0; float sum = 0;
            for (int x = -7; x <= 7; x++) for (int z = -7; z <= 7; z++) foreach (float y in new[] { 1.5f, -3.5f })
            {
                var o = xf * new Vector3(x, y, z);
                foreach (var d in new[] { Vector3.Down, Vector3.Right, Vector3.Forward })
                { var h = sp.IntersectRay(Ray.Q(o, o + d * 6, 1)); if (h.Count == 0) continue; hit++; sum += ((Vector3)h["position"]).DistanceTo(o); }
            }
            Cr($"{who}: {name} walls and floors {hit} of 1350 rays, {sum:0.0} m in all");
        }
        Cr($"{who}: tram line {TramNetwork.Linked}");
    }

    void CrWorld(int t, PlayerController pc)
    {
        if (t == 60) CrWorldState("host");
        if (t == 80) Cr(_events.Scp049 is { } d49 && IsInstanceValid(d49) ? "049: " + d49.TestCoop(pc) : "049: not on this map");
        if (t == 120)
        {
            // the joiner at the remote door control's lever, off; then on
            var room = _facility.Layout.Rooms.First(r => r.Template.Name == "room2ccont"); var lv = _facility.LeverByObj[(room, 5)];
            var inward = (Units.FromBlitz(room.X, 0, room.Z) - lv.GlobalPosition) with { Y = 0 };
            CrPut(pc, lv.GlobalPosition + inward.Normalized() * 0.8f + Vector3.Down * 1.2f, lv.GlobalPosition);
            pc.Room = room;   // (CB only counts you as upstairs in the room you came up in)
            lv.Pitch = -80; lv.Refresh(); if (_events.Find("room079") is { } e79) e79.State2 = 1;
            foreach (var g in new[] { "gateaentrance", "exit1" }) if (_events.Find(g) is { } ge) ge.State3 = 0;
        }
        if (t == 200) { var room = _facility.Layout.Rooms.First(r => r.Template.Name == "room2ccont"); var lv = _facility.LeverByObj[(room, 5)]; Cr($"lever off: control {DoorNode.RemoteDoorOn}, joiner in {pc.Room?.Template.Name}"); lv.Pitch = 80; lv.Refresh(); }
        if (t == 330) Cr($"lever on: control {DoorNode.RemoteDoorOn}, {ScpcbD.Annex.AnnexScp079.Describe()}, gate events {_events.Find("gateaentrance")?.State3} {_events.Find("exit1")?.State3}");
        if (t == 340) Cr("done");
    }

    readonly Dictionary<ulong, (Vector3 first, Vector3 last, float jump, float way, string name)> _crWalk = new();
    void CrWalkSeen(int t)
    {
        var room = _facility.Layout.Rooms.First(r => r.Template.Name == "room3servers2"); var c = Units.FromBlitz(room.X, 0, room.Z);
        foreach (var n in _puppets.Values)
        {
            if (!IsInstanceValid(n) || n.GlobalPosition.DistanceTo(c) > 14) continue;
            var p = n.GlobalPosition; ulong id = n.GetInstanceId();
            if (!_crWalk.TryGetValue(id, out var w)) w = (p, p, 0, 0, n.Name);
            float d = p.DistanceTo(w.last); _crWalk[id] = (w.first, p, Mathf.Max(w.jump, d), w.way + d, w.name);
        }
        if (t % 700 == 699) foreach (var w in _crWalk.Values) Cr($"joiner sees {w.name}: walked {w.way:0.0} m, biggest step {w.jump:0.00} m, now {w.last - c:0.0} from the middle");
    }

    void CrSaveState(string who)
    {
        foreach (var n in NetNpcs().Where(n => n is NpcMtf or Npc173 || n.Name.ToString() is var s && (s.Contains("105") || s.Contains("Iris") || s.Contains("Able") || s.Contains("076"))))
            Cr($"{who}: {n.GetType().Name} {n.Name} at {n.GlobalPosition:0} visible {n.Visible}{(n is Npc173 x ? $" cage {x.CageShown}" : "")}");
        var p = ScpcbD.Annex.AnnexScp079.PlugState;
        Cr($"{who}: {ScpcbD.Annex.AnnexScp079.Describe()} plug there {p.there} pulled {p.pull:0}");
        foreach (var g in _facility.Layout.Rooms.Where(r => r.Template.Name == "gateaentrance")) if (_facility.DoorFor(g.RoomDoors[1]) is { } d) Cr($"{who}: gate {d.GlobalPosition:0} open {d.Open} locked {d.Locked}");
    }
}
