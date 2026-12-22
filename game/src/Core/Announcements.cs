using Godot;
using ScpcbD.Player;

namespace ScpcbD.Core;

/// <summary>PlayAnnouncement: the facility intercom, one stream at a time (a new one cuts the last).
/// Co-op: the intercom is everyone's (it used to play on the host's machine alone; user 2026-12-21, cover the gaps).</summary>
public static class Announcements
{
    public static Node? Parent;
    static AudioStreamPlayer? _current;
    /// <summary>Host: a sound to one joined player's machine, in their head.</summary>
    public static System.Action<PlayerController, string>? SendTo;

    /// <summary>To every player.</summary>
    public static void Play(string cbPath)
    {
        if (Parent == null || !GodotObject.IsInstanceValid(Parent)) return;
        if (Players.All.Count < 2) { PlayFor(Players.Local, cbPath); return; }
        foreach (var p in Players.All.ToArray()) PlayFor(p, cbPath);
    }

    /// <summary>To one player (the MTF's intercom reaches only those in the facility proper).</summary>
    public static void PlayFor(PlayerController? p, string cbPath)
    {
        if (Parent == null || !GodotObject.IsInstanceValid(Parent)) return;
        if (p != null && !GodotObject.IsInstanceValid(p)) return;
        if (p == null || p.IsLocal)
        {
            using var __f = Players.FocusOn(Players.Local);
            if (_current != null && GodotObject.IsInstanceValid(_current)) _current.QueueFree();
            _current = World.Sfx.Play2D(Parent, cbPath);
            return;
        }
        // sent to them alone (Play2D on them would also play where they stand, for everyone near them: an echo per player)
        if (SendTo != null) SendTo(p, cbPath);
        else using (Players.FocusOn(p)) World.Sfx.Play2D(Parent, cbPath);
    }
}
