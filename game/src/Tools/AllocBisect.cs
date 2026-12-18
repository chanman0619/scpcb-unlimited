using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.Tools;

/// <summary>
/// --allocbisect: after the game settles, measures managed allocation (bytes/s) with everything running, then with
/// all nodes of one script type paused (process + physics process off), one type at a time, 2 s each. Writes the
/// drop per type to allocbisect.log in the scpcb-d folder and quits.
/// </summary>
public partial class AllocBisect : Node
{
    List<(string type, List<Node> nodes)> _groups = new();
    int _step = -2; double _t; long _a0; double _base;
    readonly List<string> _out = new();

    public override void _Ready() { ProcessMode = ProcessModeEnum.Always; ProcessPriority = -1000; }

    void Collect()
    {
        var all = new List<Node>();
        void Walk(Node n) { all.Add(n); foreach (var c in n.GetChildren()) Walk(c); }
        Walk(GetTree().Root);
        _groups = all.Where(n => n != this && n.GetType().Namespace?.StartsWith("ScpcbD") == true)
            .GroupBy(n => n.GetType().Name).Select(g => (g.Key, g.ToList())).OrderBy(g => g.Key).ToList();
    }

    static void Set(List<Node> ns, bool on) { foreach (var n in ns) if (IsInstanceValid(n)) { n.SetProcess(on); n.SetPhysicsProcess(on); } }

    public override void _Process(double delta)
    {
        _t += delta;
        if (_step == -2) { if (_t < 3) return; Collect(); _step = -1; _t = 0; _a0 = System.GC.GetTotalAllocatedBytes(); return; }
        if (_t < 2) return;
        double rate = (System.GC.GetTotalAllocatedBytes() - _a0) / _t / 1024.0;
        if (_step == -1) { _base = rate; _out.Add($"baseline {rate:0} KB/s, {_groups.Count} types"); }
        else
        {
            Set(_groups[_step].nodes, true);
            _out.Add($"{_base - rate,8:0} KB/s less without {_groups[_step].type} (x{_groups[_step].nodes.Count})");
        }
        _step++;
        if (_step >= _groups.Count)
        {
            var lines = new List<string> { _out[0] };
            lines.AddRange(_out.Skip(1).OrderByDescending(l => double.Parse(l.Trim().Split(' ')[0])));
            System.IO.File.WriteAllLines(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "allocbisect.log"), lines);
            GetTree().Quit(); return;
        }
        Set(_groups[_step].nodes, false);
        _t = 0; _a0 = System.GC.GetTotalAllocatedBytes();
    }
}
