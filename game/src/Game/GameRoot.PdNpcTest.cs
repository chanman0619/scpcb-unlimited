using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game;

/// <summary>
/// --pdnpc=N[:speed]: drops the N autonomous NPCs nearest the player into the pocket dimension at frame 100
/// (as a sinkhole does), runs at the given time scale (default 4) and prints each one's fate (with --pdlog
/// the steps too) and a summary once all are out or dead, then quits.
/// </summary>
public partial class GameRoot
{
    List<NpcHuman>? _pdNpcs;
    int _pdN;

    void PdNpcTest()
    {
        var arg = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--pdnpc="));
        if (arg == null) return;
        if (_frames == 100)
        {
            var parts = arg[8..].Split(':');
            _pdN = int.Parse(parts[0]);
            Engine.TimeScale = parts.Length > 1 ? float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : 4;
            _pdNpcs = NpcHuman.All.Where(h => IsInstanceValid(h) && !h.IsDead && h.Autonomous)
                .OrderBy(h => h.GlobalPosition.DistanceTo(_player.GlobalPosition)).Take(_pdN).ToList();
            foreach (var h in _pdNpcs) h.EnterPocketDimension();
            GD.Print($"pdnpc: dropped {_pdNpcs.Count} NPCs into the pocket dimension");
        }
        if (_pdNpcs == null || _frames % 60 != 0) return;
        int inside = _pdNpcs.Count(h => IsInstanceValid(h) && h.InPocketDimension);
        if (_frames % 600 == 0) GD.Print($"pdnpc: {inside} still inside: " + string.Join(", ", _pdNpcs.Where(h => h.InPocketDimension).Select(h => $"{h.Name} area {h.PdState} hp {h.Health:0} y {h.GlobalPosition.Y:0.0}")));
        if (inside == 0 || _frames > 100 + 60 * 60 * 12)
        {
            int dead = _pdNpcs.Count(h => !IsInstanceValid(h) || h.IsDead), alive = _pdNpcs.Count - dead;
            GD.Print($"pdnpc: done - {alive} escaped/alive ({inside} still inside), {dead} died");
            GetTree().Quit();
        }
    }
}
