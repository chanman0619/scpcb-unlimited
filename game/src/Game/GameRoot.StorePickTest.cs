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
        if (!CmdArgs.All.Contains("--storepick")) return;
        if (_frames == 100)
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
        if (step == 5)
        {
            bool ok = _inventory.ClosestItem == item;
            if (ok) _spOk++; else _spFail++;
            GD.Print($"storepick: {(ok ? "ok  " : "FAIL")} {room} {item.Data.Name} closest={_inventory.ClosestItem?.Data.Name ?? "-"}");
        }
    }
}
