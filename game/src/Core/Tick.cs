using Godot;

namespace ScpcbD.Core;

/// <summary>The physics tick's number, read from the engine once a tick. For code every NPC runs every tick: asking the
/// engine each time was among the dearest lines in the game (150 people, 70 ticks a second). Physics code only: between
/// ticks it still holds the last one.</summary>
public static class Tick
{
    static ulong _f;
    static bool _hooked, _live;
    public static ulong Frame => _live ? _f : Engine.GetPhysicsFrames();

    public static void Hook(SceneTree tree)
    {
        if (_hooked) return;
        _hooked = true;
        tree.PhysicsFrame += () => { _f = Engine.GetPhysicsFrames(); _live = true; };   // sent before any node's physics tick
    }
}
