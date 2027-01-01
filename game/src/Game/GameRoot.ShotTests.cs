using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>Screenshot tests of 2026-12-22: --cpshots=TEMPLATE,DIR (a checkpoint room from its corridor ends, its middle and
/// the cells either side, by day of its own lights) and --doccodes=DIR (the papers with a code on them, in the hand and
/// in the Storage Clipboard).</summary>
public partial class GameRoot
{
    readonly System.Collections.Generic.Dictionary<(ulong, ScpcbD.Sim.Map.RoomInstance), int> _cpSide = new();
    readonly System.Collections.Generic.Dictionary<ulong, bool> _cpIn = new(); int _cpInOut;
    readonly System.Collections.Generic.Dictionary<string, int> _cpCross = new();
    bool _caught;
    bool _escSnagged;
    ScpcbD.World.Npcs.NpcHuman? _escG, _escS; ScpcbD.Sim.Map.RoomInstance? _escCp;
    System.Collections.Generic.List<ScpcbD.Sim.Map.RoomInstance> _mzRooms = new();
    void ShotTestsTick()
    {
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--cpshots=")) is { } cs)
        {
            int cut = cs.IndexOf(','); string tmpl = cs[10..cut], dir = cs[(cut + 1)..];
            if (_facility.FindRoom(tmpl) is not { } room || !_facility.RoomNodes.TryGetValue(room, out var node)) { if (_frames == 60) { GD.Print($"cpshots: no {tmpl}"); FastExit.Quit(GetTree()); } return; }
            // (room-local metres, facing yaw in degrees; -z is the way in)
            (Vector3 at, float yaw)[] views = { (new(0, 0, 10.5f), 0), (new(1.2f, 0, 7.0f), 0), (new(-1.5f, 0, 2.6f), 0), (new(0, 0, -10.5f), 180), (new(-1.2f, 0, -7.0f), 180), (new(1.5f, 0, -2.6f), 180), (new(0, 0, 0.2f), 90) };
            int i = (_frames - 100) / 60, f = (_frames - 100) % 60;
            if (_frames == 60) GD.Print($"cpshots: {tmpl} at ({room.GridX},{room.GridY}) angle {room.Angle}, {_facility.Layout.Rooms.Count(r => r.Template.Name == tmpl)} on this map; " +
                string.Join(" ", _facility.Doors.Where(d => new Vector2(d.GlobalPosition.X - node.GlobalPosition.X, d.GlobalPosition.Z - node.GlobalPosition.Z).Length() < 9 && d.Data.Y == 0).Select(d => $"[{node.ToLocal(d.GlobalPosition):0.0} kind {d.Data.Kind} key {d.Data.KeyCard} linked {d.LinkedDoor != null} buttons {d.Data.HasButton[0]}/{d.Data.HasButton[1]}]")));
            if (_frames < 100) return;
            if (i >= views.Length) { FastExit.Quit(GetTree()); return; }
            var (at, yaw) = views[i];
            if (f == 0)
            {
                foreach (var d in _facility.Doors) if (new Vector2(d.GlobalPosition.X - node.GlobalPosition.X, d.GlobalPosition.Z - node.GlobalPosition.Z).Length() is > 7 and < 9) d.Open = true;   // (the end doors, out of the picture)
                _player.Teleport(node.ToGlobal(at + Vector3.Up * 0.1f), node.GlobalRotation.Y + Mathf.DegToRad(yaw));
            }
            if (f == 45) { System.IO.Directory.CreateDirectory(dir); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{tmpl}_{i}.png"); }
        }
        // --lead106 (with --annex): he comes at the player in a containment room, through its wall; --stain106: the player steps
        // in what he left; --stain173: it stands in one spot out of sight, then what's on the floor
        if (CmdArgs.All.Contains("--lead106") && Scp106 is { } l6 && ScpcbD.Annex.Annex.Current is { } lx)
        {
            var m = lx.Modules[0];
            if (_frames == 150) { ScpcbD.Player.PlayerController.GodMode = true; _player.Teleport(m.W(new Vector3(2.4f, 0.7f, 2.6f)), 0); }
            if (_frames == 200) { l6.B = Bz(m.W(new Vector3(2.4f, 0.9f, -1.6f))); l6.State = -10; l6.Frame = 284; }
            if (_frames > 200 && _frames % 35 == 0) GD.Print($"[cross] lead106 {(_frames - 200) / 70f:0.0} s: z {m.L(l6.GlobalPosition).Z:0.00} speed {l6.CurrSpeed:0.000} stains {ScpcbD.World.Npcs.Npc106.Stains}");
            if (_frames == 200 + 70 * 16) FastExit.Quit(GetTree());
        }
        if (CmdArgs.All.Contains("--stain106") && Scp106 is { } s6)
        {
            if (_frames == 200) { ScpcbD.Player.PlayerController.GodMode = true; s6.State = 9000; s6.TestStain(_player.GlobalPosition + Vector3.Down * 0.6f); }
            if (_frames is 199 or 230 or 300) GD.Print($"[cross] stain106: state {s6.State:0} stains {ScpcbD.World.Npcs.Npc106.Stains} speed x{_player.SpeedWantOwn:0.00}");
            if (_frames == 330) FastExit.Quit(GetTree());
        }
        // --stain106npc: someone of the population stands in his stains for 10 s: his wait for the player mustn't run down any faster
        if (CmdArgs.All.Contains("--stain106npc") && Scp106 is { } sn)
        {
            if (_frames == 200) { ScpcbD.Player.PlayerController.GodMode = true; sn.State = 9000; }
            if (_frames is >= 200 and < 900 && _frames % 20 == 0 && ScpcbD.World.Npcs.NpcHuman.All.FirstOrDefault(h => IsInstanceValid(h) && !h.IsDead && h.Autonomous) is { } sh)
                sn.TestStain(sh.GlobalPosition + Vector3.Down * 0.6f);
            if (_frames >= 200 && _frames % 100 == 0) GD.Print($"[cross] stain106npc {(_frames - 200) / 70f:0.0} s: state {sn.State:0} stains {ScpcbD.World.Npcs.Npc106.Stains} chases player {sn.ChasesPlayer}");
            if (_frames == 910) FastExit.Quit(GetTree());
        }
        if (CmdArgs.All.Contains("--stain173") && Scp173 is { } s7)
        {
            if (_frames == 150) { ScpcbD.World.Npcs.Npc173.StainAfter = 100; s7.ModelVisible = true; s7.Idle = 1; GD.Print($"[cross] stain173: decals near {CbDecal.Live.Count(d => d.GlobalPosition.DistanceTo(s7.GlobalPosition) < 1.6f)}, visible {s7.ModelVisible} idle {s7.Idle}"); }
            if (_frames % 60 == 0) GD.Print($"stain173 {s7.TestStood}");
            if (_frames > 150) s7.ModelVisible = true;
            if (_frames == 420) { GD.Print($"[cross] stain173: decals near {CbDecal.Live.Count(d => d.GlobalPosition.DistanceTo(s7.GlobalPosition) < 1.6f)}"); FastExit.Quit(GetTree()); }
        }
        // --catch106: SCP-106 walks up to the player standing still, 4 units off: does he take them to the pocket dimension?
        if (CmdArgs.All.Contains("--catch106") && Scp106 is { } om)
        {
            if (_frames == 200) { om.HuntsPeople = false; om.B = Bz(_player.GlobalPosition) + new Vector3(0, 0.15f, 4); om.State = -10; om.Frame = 284; }
            if (_frames > 200 && !_caught && _player.FallTimer < 0) { _caught = true; GD.Print($"[catch106] grabbed at {(_frames - 200) / 70f:0.0} s"); }
            bool pd = _facility.PlayerRoom?.Template.Name == "pocketdimension";
            if (pd || _frames == 200 + 70 * 25)
            {
                GD.Print(pd ? $"[catch106] in the pocket dimension at {(_frames - 200) / 70f:0.0} s" : $"[catch106] BAD: not taken; 106 {om.B.DistanceTo(Bz(_player.GlobalPosition)):0.00} away, frame {om.Frame:0.0}, state {om.State:0}");
                FastExit.Quit(GetTree());
            }
        }
        // --mtfzone: stands 2 s each in rooms outside the entrance zones that line up with a gate (z within 30 units), one
        // of the living quarters' and the checkpoint, then in the entrance zone: Nine-Tailed Fox may come only there
        if (CmdArgs.All.Contains("--mtfzone") && _frames >= 100)
        {
            var lay = _facility.Layout;
            string Zn(ScpcbD.Sim.Map.RoomInstance r) => r.Region >= 0 && r.Region < lay.Regions.Count ? lay.Regions[r.Region].TypeName : "-";
            if (_frames == 100)
            {
                var gates = lay.Rooms.Where(r => r.Template.Name == "gateaentrance").ToList();
                var on = lay.Rooms.Where(r => r.Y == 0 && r.Template.Name != "gateaentrance" && !ScpcbD.Sim.Map.MapGenerator.IsAnnex(r.Template)).ToList();
                var lined = on.Where(r => Zn(r) is "HCZ" or "SHCZ" or "LCZ" && gates.Any(g => Mathf.Abs(g.Z - r.Z) < 30)).ToList();
                GD.Print($"[mtfzone] {gates.Count} gates; lined up with one: {string.Join(", ", lined.GroupBy(Zn).Select(g => $"{g.Key} {g.Count()} of {on.Count(r => Zn(r) == g.Key)} rooms"))}");
                _mzRooms = lined.Where((_, i) => i % Mathf.Max(1, lined.Count / 8) == 0).Take(8).ToList();
                _mzRooms.AddRange(on.Where(r => Zn(r) == "LQZ").Take(1)); _mzRooms.AddRange(on.Where(r => r.Template.Name == "checkpoint2").Take(1));
                _mzRooms.AddRange(on.Where(r => Zn(r) == "EZ" && !r.Template.Name.StartsWith("checkpoint")).Take(1));
                _player.Noclip = true;
            }
            int k = (_frames - 100) / 140;
            if (WorldState.MtfTimer > 0 || k >= _mzRooms.Count)
            {
                var pr = _facility.PlayerRoom;
                GD.Print(WorldState.MtfTimer > 0 ? $"[mtfzone] {(pr != null && Zn(pr) == "EZ" ? "ok" : "BAD")}: they came in {(pr == null ? "-" : Zn(pr) + " " + pr.Template.Name)}, stop {k + 1} of {_mzRooms.Count}" : "[mtfzone] BAD: they never came");
                FastExit.Quit(GetTree());
            }
            else { var r = _mzRooms[k]; _player.Teleport(Units.FromBlitz(r.X, r.Y + 0.6f, r.Z), 0); }
        }
        // --escortcp (with --poplog): a guard and a frightened scientist in heavy containment, a room short of the locked
        // down entrance checkpoint, the player under its floor (within the 12 units that lock it): do they get through?
        if (CmdArgs.All.Any(a => a.StartsWith("--escortcp")) && _frames >= 200)
        {
            var lay = _facility.Layout;
            if (_frames == 200)
                foreach (var cp in lay.Rooms.Where(r => r.Template.Name == "checkpoint2").OrderBy(r => lay.Rooms.Where(q => q.Template.Name == "008").Min(q => Mathf.Abs(q.X - r.X) + Mathf.Abs(q.Z - r.Z))))
                {
                    var side = lay.Rooms.FirstOrDefault(r => r.Y == 0 && Mathf.Abs(r.GridX - cp.GridX) + Mathf.Abs(r.GridY - cp.GridY) == 1 && r.Region >= 0 && lay.Regions[r.Region].Type == 1);
                    if (side == null || ScpcbD.World.Npcs.Population.NearestNav(Units.FromBlitz(side.X, 0.3f, side.Z)) is not { } at) continue;
                    var all = ScpcbD.World.Npcs.NpcHuman.All.Where(h => !h.IsDead && h.Group == null && h.ScpTag == "" && !h.WearsScp && h.KeyLevel > 0).ToList();
                    _escG = all.FirstOrDefault(h => h.Role == ScpcbD.World.Npcs.HumanRole.Guard); _escS = all.FirstOrDefault(h => h.Role == ScpcbD.World.Npcs.HumanRole.Scientist);
                    if (_escG == null || _escS == null) break;
                    _escG.GlobalPosition = at + Vector3.Up * 0.3f; _escS.GlobalPosition = at + Vector3.Up * 0.3f + (Units.FromBlitz(side.X, 0, side.Z) - Units.FromBlitz(cp.X, 0, cp.Z)).Normalized() * 1.2f;
                    _escG.HomeX = at.X; _escG.HomeY = at.Y; _escG.HomeZ = at.Z;
                    _escG.TestForget(); _escS.TestForget();
                    foreach (var h in ScpcbD.World.Npcs.NpcHuman.All) if (h != _escG && h != _escS) { h.ProcessMode = ProcessModeEnum.Disabled; h.NoGroup = true; }   // just these two
                    _player.Noclip = true; _player.Teleport(Units.FromBlitz(cp.X, 0, cp.Z) + Vector3.Down * 12, 0); _escCp = cp;
                    if (CmdArgs.All.Contains("--escgroup")) ScpcbD.World.Npcs.NpcHuman.TestPair(_escG, _escS);
                    if (CmdArgs.All.Contains("--escortcp=lifted"))   // only the walk through: the lockdown already lifted
                        GD.Print($"[escortcp] lifted: {lay.Rooms.Where(r => r.Template.Name == "008").Any(r => ScpcbD.Game.Events.EventSystem.Current?.NpcLiftLockdown(r) == true)}");
                    GD.Print($"[escortcp] {_escG.Name} (key {_escG.KeyLevel}) and {_escS.Name} (key {_escS.KeyLevel}) in {side.Template.Name}, checkpoint at ({cp.GridX},{cp.GridY})");
                    break;
                }
            if (_escCp == null) { GD.Print("[escortcp] could not be staged"); FastExit.Quit(GetTree()); return; }
            if (IsInstanceValid(_escS) && _frames < 200 + 70 * 20) _escS!.Fear = 60;
            if (CmdArgs.All.Contains("--escsnag") && !_escSnagged && IsInstanceValid(_escG) && _facility.RoomNodes.TryGetValue(_escCp, out var snn) && snn.ToLocal(_escG!.GlobalPosition) is { Z: > 6.6f and < 8 } snl && Mathf.Abs(snl.X) < 2)
            { _escSnagged = true; _escG.TestSnag(snn.ToGlobal(new Vector3(0.4f, snl.Y, 7.7f))); }
            bool gOk = IsInstanceValid(_escG) && !_escG!.IsDead, sOk = IsInstanceValid(_escS) && !_escS!.IsDead;
            string Wh(ScpcbD.World.Npcs.NpcHuman n) => (_facility.RoomNodes.TryGetValue(_escCp, out var cpn) ? cpn.ToLocal(n.GlobalPosition).ToString("0.0") + " " : "") + (_facility.RoomAt(n.GlobalPosition) is { } r ? (r.Region >= 0 ? lay.Regions[r.Region].Label : "-") + " " + r.Template.Name : "?");
            var lk = lay.Doors.Where(d => d.Room == _escCp && d.KeyCard == 5).Select(d => _facility.DoorFor(d)).ToList();
            int t = (_frames - 200) / 70;
            if ((_frames - 200) % 700 == 0)
                foreach (var w in new[] { _escG, _escS }) if (w != null && IsInstanceValid(w)) GD.Print($"[esctouch] {t}s {w.Name} {w.TouchLog}"); GD.Print($"[escortcp] t={t}s guard {(gOk ? Wh(_escG!) + " | " + _escG!.WatchState + $" key {_escG.KeyLevel}" : "gone")} || scientist {(sOk ? Wh(_escS!) + " | " + _escS!.WatchState + " follows " + _escS.TestLeader : "gone")} || locked {lk.Count(d => d?.Locked == true)}/{lk.Count}");
            bool through = sOk && _facility.RoomAt(_escS!.GlobalPosition) is { Region: >= 0 } sr && lay.Regions[sr.Region] is { Type: 2, Kind: 0 } && sr != _escCp;
            if (through || !gOk && !sOk || t >= 900) { GD.Print($"[escortcp] {(through ? "ok: the scientist is in the entrance zone" : "BAD: not through")} at {t} s"); FastExit.Quit(GetTree()); }
        }
        // --cpnpc: do the facility's people walk through the layout 7 checkpoints? (a crossing: from one side of the
        // middle line to the other, 1.5 m clear of it)
        if (CmdArgs.All.Contains("--cpnpc"))
        {
            foreach (var n in ScpcbD.World.Npcs.NpcHuman.All)
            {
                if (!IsInstanceValid(n) || !n.IsInsideTree()) continue;
                // into and out of the super heavy zones, whatever the way in is
                if (_facility.RoomAt(n.GlobalPosition) is { Region: >= 0 } nr && nr.Region < _facility.Layout.Regions.Count)
                {
                    bool shz = _facility.Layout.Regions[nr.Region].Kind == ScpcbD.Sim.Map.MapGenerator.KindShz && nr.Template.Name != ScpcbD.Sim.Map.Checkpoints.Shz;
                    if (nr.Template.Name != ScpcbD.Sim.Map.Checkpoints.Shz) { if (_cpIn.TryGetValue(n.GetInstanceId(), out bool wasIn) && wasIn != shz) _cpInOut++; _cpIn[n.GetInstanceId()] = shz; }
                }
                foreach (var (r, node) in _facility.RoomNodes)
                {
                    if (r.Template.Name is not (ScpcbD.Sim.Map.Checkpoints.Shz or ScpcbD.Sim.Map.Checkpoints.Lqz) || node.GlobalPosition.DistanceSquaredTo(n.GlobalPosition) > 100) continue;
                    var l = node.ToLocal(n.GlobalPosition);
                    if (Mathf.Abs(l.X) > 5 || Mathf.Abs(l.Z) is < 1.5f or > 8 || Mathf.Abs(l.Y) > 3) continue;
                    int side = l.Z > 0 ? 1 : -1; var k = (n.GetInstanceId(), r);
                    if (_cpSide.TryGetValue(k, out int was) && was != side) { _cpCross.TryGetValue(r.Template.Name, out int c); _cpCross[r.Template.Name] = c + 1; }
                    _cpSide[k] = side;
                }
            }
            if (_frames % 700 == 0) GD.Print($"cpnpc f {_frames}: seen in {_cpSide.Keys.GroupBy(k => k.Item2.Template.Name).Select(g => g.Key + " " + g.Count()).DefaultIfEmpty("none").Aggregate((x, y) => x + ", " + y)}; in super heavy zones now {_cpIn.Values.Count(v => v)}, went in or out {_cpInOut}; crossings {string.Join(", ", _cpCross.Select(c => c.Key + " " + c.Value))}");
        }
        // --detectortest[=joiner]: each player through a detector arch with nothing on them, then with a coin in a wallet
        if (CmdArgs.All.Contains("--detectortest"))
        {
            int t = _frames - (ScpcbD.Net.CoopNet.IsHost ? 1700 : 500);
            if (t % 70 == 0 && t >= 0 && (t <= 560 || ScpcbD.Net.CoopNet.IsClient)) GD.Print($"[detector] t {t} passes {MetalDetectors.Passes} alarms {MetalDetectors.Alarms}");
            if (!ScpcbD.Net.CoopNet.IsClient && t >= 0 && _facility.FindRoom(ScpcbD.Sim.Map.Checkpoints.Lqz) is { } lr && _facility.RoomNodes.TryGetValue(lr, out var ln))
            {
                int side = 1;
                foreach (var p in ScpcbD.Player.Players.All)
                {
                    side = -side;
                    if (t == 0) for (int i = 0; i < p.Inv!.Slots.Length; i++) p.Inv.Slots[i] = null;
                    if (t == 210)
                    {
                        var b = Bz(p.GlobalPosition);
                        var w = _facility.SpawnItem("Wallet", "wallet", b.X, b.Y, b.Z); var c = _facility.SpawnItem("Coin", "coin", b.X, b.Y, b.Z);
                        w.Data.Picked = c.Data.Picked = true; w.Visible = c.Visible = false; w.Data.EnsureSlots(); w.Data.InvSlots = System.Math.Max(w.Data.InvSlots, 1); w.Data.SecondInv[0] = c.Data; p.Inv!.Slots[0] = w;
                    }
                    if (t is 100 or 300) p.Teleport(ln.ToGlobal(new Vector3(side * ScpcbD.Sim.Map.Checkpoints.ArchX, 0.1f, -1.2f)), ln.GlobalRotation.Y + Mathf.Pi);
                    if (t is 150 or 350) p.Teleport(ln.ToGlobal(new Vector3(side * ScpcbD.Sim.Map.Checkpoints.ArchX, 0.1f, 0.9f)), ln.GlobalRotation.Y + Mathf.Pi);
                }
            }
            if (t == 570 && !ScpcbD.Net.CoopNet.Active) FastExit.Quit(GetTree());
        }
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--doccodes=")) is { } dc)
        {
            string dir = dc[11..];
            string[] names = { DocCodes.BurntNote, DocCodes.Doc372, "Class D Orientation Leaflet (D-ALICE)" };
            ItemNode Give(string n)
            {
                var b = Bz(_player.GlobalPosition); bool leaf = ScpcbD.Game.Events.EventSystem.LeafletDesignation(n) != null;
                var it = _facility.SpawnItem(leaf ? ScpcbD.Game.Events.EventSystem.Leaflet : n, "paper", b.X, b.Y, b.Z);
                it.Data.Name = n; it.Data.Picked = true; it.Visible = false;
                return it;
            }
            for (int i = 0; i < names.Length; i++)
            {
                int f = _frames - 60 - i * 40;
                if (f == 0) { var it = Give(names[i]); _inventory.Slots[i] = it; _inventory.SelectedItem = it; }
                if (f == 30) { System.IO.Directory.CreateDirectory(dir); GetViewport().GetTexture().GetImage().SavePng($"{dir}/doc_{i}.png"); _inventory.SelectedItem = null; }
            }
            if (_frames == 200) ScpcbD.Annex.Annex.Current!.Ui.ShowBinder(names.Select(n => Give(n).Data).ToList());
            if (_frames == 240)
            {
                GetViewport().GetTexture().GetImage().SavePng($"{dir}/binder_0.png");
                GD.Print($"doccodes: access code {KeypadUi.AccessCode}, tunnel door {DocCodes.CodeOn(DocCodes.Doc372)}; keypad doors {string.Join(" ", _facility.Doors.Where(d => int.TryParse(d.Data.Code, out _)).Select(d => $"{d.Data.Room?.Template.Name ?? "annex"}:{d.Data.Code}").Distinct())}");
                FastExit.Quit(GetTree());
            }
        }
    }
}
