namespace ScpcbD.World.Npcs;

// This file must stay the class's first by name. Godot finds a C# method by comparing names down the class's list, in
// the order the files are compiled: with some 300 methods, each person's tick cost about 10 us before a line of it ran.
// It also asks for _Notification with every notification, and without one here goes down the whole list to find none.
public partial class NpcHuman
{
    public override void _Notification(int what) { if (what == NotificationPathRenamed || what == NotificationEnterTree) _nodeName = null; }

    // The node's name as a string, kept while it's in the scene: every Name read makes a new engine string, and "is this one an SCP"
    // reads it for everybody, many times a tick.
    string? _nodeName, _numOf, _num;
    string NodeName => _nodeName ?? (IsInsideTree() ? _nodeName = Name.ToString() : Name.ToString());
    /// <summary>"032" for one called SCP-032, else null.</summary>
    public string? ScpNumber { get { var n = DisplayName; if (!ReferenceEquals(n, _numOf)) { _numOf = n; _num = n.StartsWith("SCP-", System.StringComparison.Ordinal) ? n[4..] : null; } return _num; } }
    public override void _PhysicsProcess(double delta) => PhysicsTick(delta);
    static readonly string[] ActName = System.Array.ConvertAll(System.Enum.GetNames<Goal>(), g => "npc.act " + g);   // (--loadprof)
}
