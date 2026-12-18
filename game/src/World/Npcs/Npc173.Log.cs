using System.IO;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>
/// Always-on encounter log for SCP-173 (user request 2026-12-10): appends to scpcb-d/173.log whenever
/// 173 is within 10 units of the player. One line when what it is doing changes, one a second while
/// within 3 units, every kill attempt, and a WARN when it sits next to the player without killing.
/// </summary>
public partial class Npc173
{
    static StreamWriter? _log;
    static bool _logTried;
    string _branch = "";        // what the AI did this tick
    bool _logSees, _logCanMove;
    string _lastPhase = "";
    double _lastLineAt, _closeSince = -1;

    static void LogLine(string s)
    {
        if (!_logTried)
        {
            _logTried = true;
            try
            {
                var path = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "173.log"));
                _log = new StreamWriter(path, append: true) { AutoFlush = true };
                _log.WriteLine($"=== session {System.DateTime.Now:yyyy-MM-dd HH:mm:ss} args [{string.Join(" ", ScpcbD.Core.CmdArgs.All)}]");
            }
            catch { _log = null; }
        }
        _log?.WriteLine($"[{System.DateTime.Now:HH:mm:ss}] {s}");
    }

    void LogTick(float dist)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (dist >= 10) { if (_lastPhase != "") { LogLine($"t={now:0.0} away ({dist:0.0}u)"); _lastPhase = ""; } _closeSince = -1; return; }
        string phase = $"{_branch} sees={(_logSees ? 1 : 0)} canMove={(_logCanMove ? 1 : 0)} idle={Idle}";
        bool close = dist < 3;
        if (phase != _lastPhase || (close && now - _lastLineAt >= 1))
        {
            string sight = _logSees ? "" : $" blockedBy=[{SightBlocker()}]";
            string hits = "";
            for (int i = 0; i < GetSlideCollisionCount(); i++)
                hits += (i > 0 ? "," : "") + ((Node)GetSlideCollision(i).GetCollider()).GetParent()?.Name + "/" + ((Node)GetSlideCollision(i).GetCollider()).Name;
            var seed = Facility.Layout.Seed;
            LogLine($"t={now:0.0} seed {seed} dist {dist:0.00} {phase} inView={(InView() ? 1 : 0)} blink {Player.BlinkTimer:0} killTimer {Player.KillTimer:0} model={(ModelVisible ? 1 : 0)} " +
                    $"drag {(_drag.Playing ? _drag.VolumeDb.ToString("0") + "dB" : "off")} st {State:0.00} win {_winVol:0.00} " +
                    $"room {Facility.PlayerRoom?.Template.Name ?? "-"} at {B.ToString("0.0")} pl {PB.ToString("0.0")}{sight}{(hits != "" ? " hits [" + hits + "]" : "")}");
            _lastPhase = phase; _lastLineAt = now;
        }
        // next to the player, not watched, and still alive after 2 s: something is wrong
        if (dist < 1.2f && _logCanMove && Player.KillTimer >= 0)
        {
            if (_closeSince < 0) _closeSince = now;
            else if (now - _closeSince > 2) { LogLine($"t={now:0.0} WARN 173 free to move {dist:0.00}u from the player for {now - _closeSince:0.0}s without killing: {phase} blockedBy=[{SightBlocker()}]"); _closeSince = now; }
        }
        else _closeSince = -1;
    }
}
