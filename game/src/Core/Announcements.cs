using Godot;

namespace ScpcbD.Core;

/// <summary>PlayAnnouncement: the facility intercom, one stream at a time (a new one cuts the last).</summary>
public static class Announcements
{
    public static Node? Parent;
    static AudioStreamPlayer? _current;

    public static void Play(string cbPath)
    {
        if (Parent == null || !GodotObject.IsInstanceValid(Parent)) return;
        if (_current != null && GodotObject.IsInstanceValid(_current)) _current.QueueFree();
        _current = World.Sfx.Play2D(Parent, cbPath);
    }
}
