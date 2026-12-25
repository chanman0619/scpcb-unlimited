using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;

namespace ScpcbD.Core;

/// <summary>PlayAnnouncement: the facility intercom, one voice at a time. In CB a new announcement cuts the last; here it
/// waits its turn (user 2026-12-25: the MTF's cut the PA's off). Each player's machine keeps its own queue.
/// Co-op: the intercom is everyone's (it used to play on the host's machine alone; user 2026-12-21, cover the gaps).</summary>
public static partial class Announcements
{
    static Node? _parent;
    /// <summary>The scene's event system. A new one (a load, a new game) starts with nothing waiting.</summary>
    public static Node? Parent { get => _parent; set { _parent = value; _queue.Clear(); _current = null; _playing = ""; _pump = null; } }
    static AudioStreamPlayer? _current;
    static string _playing = "";
    static readonly Queue<(string path, System.Action<AudioStreamPlayer?>? started)> _queue = new();
    static Pump? _pump;
    static double _gap;
    /// <summary>A breath between two announcements, seconds.</summary>
    const double Gap = 0.8;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--palog") >= 0;
    /// <summary>Host: an announcement for one joined player's machine, to wait its turn there.</summary>
    public static System.Action<PlayerController, string>? SendTo;
    /// <summary>Host: a sound to one joined player's machine, in their head, at once.</summary>
    public static System.Action<PlayerController, string>? SendNow;

    /// <summary>To every player. <paramref name="started"/>: when it begins on this machine (a caption).</summary>
    public static void Play(string cbPath, System.Action<AudioStreamPlayer?>? started = null)
    {
        if (Parent == null || !GodotObject.IsInstanceValid(Parent)) return;
        if (Players.All.Count < 2) { PlayFor(Players.Local, cbPath, started); return; }
        foreach (var p in Players.All.ToArray()) PlayFor(p, cbPath, p.IsLocal ? started : null);
    }

    /// <summary>To one player (the MTF's intercom reaches only those in the facility proper).</summary>
    public static void PlayFor(PlayerController? p, string cbPath, System.Action<AudioStreamPlayer?>? started = null)
    {
        if (Parent == null || !GodotObject.IsInstanceValid(Parent)) return;
        if (p != null && !GodotObject.IsInstanceValid(p)) return;
        if (p == null || p.IsLocal) { Enqueue(cbPath, started); return; }
        // sent to them alone (Play2D on them would also play where they stand, for everyone near them: an echo per player)
        if (SendTo != null) SendTo(p, cbPath);
        else using (Players.FocusOn(p)) World.Sfx.Play2D(Parent, cbPath);
    }

    /// <summary>To every player at once, cutting what's playing and dropping what waits: a recording an ending is timed to.</summary>
    public static void PlayNow(string cbPath)
    {
        if (Parent == null || !GodotObject.IsInstanceValid(Parent)) return;
        _queue.Clear();
        if (Busy) _current!.QueueFree();
        _current = null; _gap = 0;
        foreach (var p in Players.All.ToArray())
            if (!p.IsLocal) { if (SendNow != null) SendNow(p, cbPath); }
        Enqueue(cbPath);
    }

    static bool Busy => _current != null && GodotObject.IsInstanceValid(_current) && !_current.IsQueuedForDeletion() && (_current.Playing || _current.StreamPaused);

    /// <summary>On this machine: now if the intercom is free, else after what's playing and waiting. The same one twice waits once.</summary>
    public static void Enqueue(string cbPath, System.Action<AudioStreamPlayer?>? started = null)
    {
        if (Parent == null || !GodotObject.IsInstanceValid(Parent)) return;
        if (Busy && _playing == cbPath || _queue.Any(q => q.path == cbPath)) return;
        _queue.Enqueue((cbPath, started));
        if (Log) GD.Print($"[pa] {Time.GetTicksMsec() / 1000.0:0.0}s queued {cbPath}{(Busy ? $" behind {_playing} (+{_queue.Count - 1})" : "")}");
        if (_pump == null || !GodotObject.IsInstanceValid(_pump)) { _pump = new Pump { Name = "Announcements" }; Parent.AddChild(_pump); }
        Next(0);
    }

    static void Next(double dt)
    {
        if (Busy) { _gap = Gap; return; }
        if ((_gap -= dt) > 0 || _queue.Count == 0) return;
        var (path, started) = _queue.Dequeue();
        using var __f = Players.FocusOn(Players.Local);
        _current = World.Sfx.Play2D(Parent!, path); _playing = path;
        if (Log) GD.Print($"[pa] {Time.GetTicksMsec() / 1000.0:0.0}s playing {path} ({_current?.Stream?.GetLength() ?? 0:0.0} s), {_queue.Count} waiting");
        started?.Invoke(_current);
    }

    /// <summary>Stops with the game when it's paused, as the sounds do.</summary>
    sealed partial class Pump : Node
    {
        public override void _Process(double delta) => Next(delta);
    }
}
