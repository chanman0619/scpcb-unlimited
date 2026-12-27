namespace ScpcbD.Core;

/// <summary>CB's Msg / MsgTimer: one line of text at the bottom centre, fading as the timer runs out.</summary>
public static class Messages
{
    public static string Text { get => Other is { } o ? _others.TryGetValue(o, out var m) ? m.text : "" : _text; private set => _text = value; }
    static string _text = "";
    /// <summary>Remaining ticks (70/s).</summary>
    public static float Timer { get => Other is { } o ? _others.TryGetValue(o, out var m) ? m.timer : 0 : _timer; private set => _timer = value; }
    static float _timer;

    // co-op: what each other player has on their screen, so "say it unless something's up already" goes by theirs, not the host's
    static readonly System.Collections.Generic.Dictionary<ScpcbD.Player.PlayerController, (string text, float timer)> _others = new();
    static ScpcbD.Player.PlayerController? Other => ScpcbD.Player.Players.FocusIsLocal ? null : ScpcbD.Player.Players.Focus;

    /// <summary>Co-op: a message raised while the code is about another player (Players.Focus) is theirs; it shows here only
    /// when the local player is beside them (within 5 m, the world-message range). Set to see what the others would get.</summary>
    public static System.Action<ScpcbD.Player.PlayerController, string, float>? ForOther;

    public static void Show(string text, float ticks)
    {
        text = ScpcbD.Annex.Telekill.Hear(ScpcbD.Player.Players.Focus ?? ScpcbD.Player.Players.Local, text);
        if (!ScpcbD.Player.Players.FocusIsLocal && ScpcbD.Player.Players.Focus is { } other)
        {
            ForOther?.Invoke(other, text, ticks);
            _others[other] = (text, ticks);
            var me = ScpcbD.Player.Players.Local;
            if (me == null || me.GlobalPosition.DistanceTo(other.GlobalPosition) > 5f) return;
        }
        Text = text;
        Timer = ticks;
    }

    /// <summary>For everyone, wherever they are and whoever the code is about: the intercom.</summary>
    public static void ShowAll(string text, float ticks)
    {
        foreach (var p in ScpcbD.Player.Players.All) if (!p.IsLocal) { ForOther?.Invoke(p, text, ticks); _others[p] = (text, ticks); }
        Text = text;
        Timer = ticks;
    }

    public static void Tick(float fpsFactor = 1f)
    {
        if (_timer > 0) _timer = System.Math.Max(0, _timer - fpsFactor);
        if (_others.Count == 0) return;
        foreach (var p in System.Linq.Enumerable.ToArray(_others.Keys))
            if (!Godot.GodotObject.IsInstanceValid(p) || !ScpcbD.Player.Players.All.Contains(p)) _others.Remove(p);
            else if (_others[p] is { timer: > 0 } m) _others[p] = (m.text, System.Math.Max(0, m.timer - fpsFactor));
    }
}
