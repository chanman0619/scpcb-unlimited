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
