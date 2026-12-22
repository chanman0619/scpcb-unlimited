using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// --storepick: stands in the aisle of every storage room in front of each item on it, looks at it,
/// and prints whether it is grabbable (Inventory.ClosestItem), then quits.
/// </summary>
public partial class GameRoot
{
    List<(string room, ItemNode item, Vector3 feet, float yaw)>? _spTodo;
    int _spI, _spOk, _spFail;

    void StorePickTest()
    {
        if (CmdArgs.All.Contains("--cardpick") && _frames == 100)
        {
            // the Level 5 cards left in SHCZ chambers (with --shzcard: one in each): from a clear spot beside each
            _spTodo = new();
            int hits = 0, rolls = 0;
            foreach (var num in ScpcbD.Sim.Map.MapGenerator.ShzScps) for (int i = 0; i < 3000; i++) { rolls++; if (ScpcbD.Annex.AnnexModule.ShzCardRoll(ScpcbD.Annex.Annex.ModuleSeed("s" + i * 7919, num + "/shzcard"))) hits++; }
            GD.Print($"cardpick: rolled {hits} of {rolls} = {100.0 * hits / rolls:0.00}%");
            var sp = GetViewport().World3D.DirectSpaceState;
            foreach (var m in ScpcbD.Annex.Annex.Current!.Modules)
            {
                if (m.ShzCard is not { } it) continue;
                bool found = false;
                for (int k = 0; k < 72 && !found; k++)   // the second half: at a desk that hides the straight line, as the game allows
                {
                    float a = k % 12 * Mathf.Tau / 12, dist = (k % 36 / 12) switch { 0 => 0.9f, 1 => 1.2f, _ => 1.5f };
                    var o = it.GlobalPosition + new Vector3(Mathf.Cos(a) * dist, 0.5f, Mathf.Sin(a) * dist);
                    var hit = sp.IntersectRay(Ray.Q(o, o + Vector3.Down * 3, 1));
                    if (hit.Count == 0) continue;
                    var feet = (Vector3)hit["position"];
                    if (Mathf.Abs(feet.Y - m.Root.GlobalPosition.Y) > 0.15f) continue;
                    var los = sp.IntersectRay(Ray.Q(feet + Vector3.Up * 1.5f, it.GlobalPosition + Vector3.Up * 0.05f, 1)); if (los.Count > 0 && (k < 36 || ((Vector3)los["position"]).DistanceTo(it.GlobalPosition) > 0.45f)) continue;
                    var d = it.GlobalPosition - feet;
                    _spTodo.Add(("SCP-" + m.Number, it, feet, Mathf.Atan2(-d.X, -d.Z))); found = true;
                }
                if (!found) GD.Print($"cardpick: no clear spot by SCP-{m.Number}'s card at {it.GlobalPosition - m.Root.GlobalPosition}");
            }
            GD.Print($"cardpick: {_spTodo.Count} cards");
        }
        else if (!CmdArgs.All.Contains("--storepick") && !CmdArgs.All.Contains("--cardpick")) return;
        if (_frames == 100 && _spTodo == null)
        {
            _spTodo = new();
            foreach (var (r, node) in _facility.RoomNodes)
            {
                if (!ScpcbD.Sim.Map.StorageRoomSpecs.Is(r.Template.Name)) continue;
                foreach (var it in _facility.Items.Where(i => !i.Data.Picked && i.Visible))
                {
                    var lp = node.ToLocal(it.GlobalPosition);
                    if (Mathf.Abs(lp.X) > 4.6f || Mathf.Abs(lp.Z) > 8f || lp.Y < -0.5f || lp.Y > 4f) continue;
                    // stand 1.0 m out from the item towards the room's middle line
                    var stand = new Vector3(lp.X - Mathf.Sign(lp.X) * 1.0f, 0, lp.Z);
                    if (r.Template.Name.Contains("armory")) stand = new Vector3(lp.X, 0, lp.Z + (lp.Z < 0 ? 1.0f : -1.0f));
                    var feet = node.ToGlobal(stand);
                    var d = it.GlobalPosition - feet;
                    _spTodo.Add((r.Template.Name, it, feet, Mathf.Atan2(-d.X, -d.Z)));
                }
            }
            GD.Print($"storepick: {_spTodo.Count} items in storage rooms");
        }
        if (_spTodo == null || _frames < 101) return;
        int step = (_frames - 101) % 6, idx = (_frames - 101) / 6;
        if (idx >= _spTodo.Count) { if (step == 0) { GD.Print($"storepick: {_spOk} grabbable, {_spFail} not"); GetTree().Quit(); } return; }
        var (room, item, ft, yaw) = _spTodo[idx];
        if (step == 0)
        {
            _player.Teleport(ft, yaw);
            var c = _player.Camera.GlobalPosition; var dd = item.GlobalPosition - c;
            _player.SetPitch(Mathf.Atan2(dd.Y, new Vector2(dd.X, dd.Z).Length()));
        }
        // the card test: whatever lies nearer is taken first, as a player would
        if (step is 1 or 2 or 3 or 4 && CmdArgs.All.Contains("--cardpick") && _inventory.ClosestItem is { } near && near != item)
        { GD.Print($"cardpick: {room}: {near.Data.Name} (height {near.GlobalPosition.Y - ft.Y:0.00}) comes first"); near.Data.Picked = true; }
        if (step == 5)
        {
            bool ok = _inventory.ClosestItem == item;
            if (ok) _spOk++; else _spFail++;
            GD.Print($"storepick: {(ok ? "ok  " : "FAIL")} {room} {item.Data.Name} height {item.GlobalPosition.Y - ft.Y:0.00} closest={_inventory.ClosestItem?.Data.Name ?? "-"}");
        }
    }
}
