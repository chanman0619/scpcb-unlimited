using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.Annex;

/// <summary>Test: --evtour=K/N[:far], every Nth event room of the map in one go. At each the player stands outside and presses the door's own
/// button: with its SCP shut in (nothing may happen), with it out (it has to begin), and once it's over (it mustn't begin again).</summary>
public abstract partial class EventRoom
{
    static readonly string? _tour = Array.Find(ScpcbD.Core.CmdArgs.All, q => q.StartsWith("--evtour="))?[9..];
    static List<EventRoom>? _on; static int _at, _ok, _bad, _s, _w; static string _say = "";
    internal static bool Touring => _tour != null;
    /// <summary>Once a second.</summary>
    internal static void Tour(Annex a)
    {
        if (_tour == null) return; bool far = _tour.EndsWith(":far"); var kn = _tour.Split(':')[0].Split('/');
        if (_on == null)
        {
            var all = a.EventRooms.ToList(); int k = int.Parse(kn[0]), n = int.Parse(kn[1]); _on = all.Where((_, i) => i % n == k).ToList();
            GD.Print($"[evtour] seed {a.Facility?.Layout.Seed}: {all.Count} event rooms in the map, {_on.Count} in this part: {string.Join(" ", _on.Select(e => e.Scp))}");
        }
        if (_at >= _on.Count) { GD.Print($"[evtour] done: {_ok} ok, {_bad} bad"); a.GetTree().Quit(); return; }
        var r = _on[_at]; var d = r.DoorAt(far); var p = a.Player;
        void Next(string? wrong) { GD.Print($"[evtour] SCP-{r.Scp} {(wrong == null ? "OK" : "BAD: " + wrong)} |{_say}"); if (wrong == null) _ok++; else _bad++; _say = ""; _at++; _s = 0; _w = 0; }
        void Stand(float along) => p.Teleport(r.W(new Vector3(0, 0.7f, far ? r.Depth - along : along)), Mathf.DegToRad(r.RootYawDeg + (far ? 0 : 180)));
        void Shut() { foreach (var q in r._doors) if (q != null) q.Open = false; }
        if (d == null) { Next("no door at this end"); return; }
        switch (_s)
        {
            case 0: if (r.Now != Phase.Waiting) { Next($"already {r.Now}"); return; } Stand(-1.7f); Shut(); _s = 1; break;
            case 1: if (d.OpenState > 0 && ++_w < 6) { Shut(); return; } _w = 0; _say += r.Free ? " out already;" : ""; if (r.Free) { _s = 5; break; } d.Use(a.Inventory); if (!d.Open) { Next("the button doesn't open it"); return; } _s = 2; break;
            case 2: if (r.Now != Phase.Waiting) { Next("began with its SCP shut in"); return; } _say += " shut in: nothing;"; Shut(); _s = 3; break;
            case 3: r.LetOut(a.Modules.Find(q => q.Number == r.Scp)!); Stand(-1.7f); _s = 4; break;
            case 4: if (!r.Free) { if (++_w > 40) Next("its SCP didn't get out: " + r.About); return; } _s = 5; break;
            case 5: _say += $" out after {_w} s;"; _w = 0; _s = 6; Stand(-1.7f); Shut(); break;
            case 6: if (d.OpenState > 0 && ++_w < 6) { Shut(); return; } _w = 0; Stand(-1.7f); if (d.Open) Shut(); d.Use(a.Inventory); _say += $" pressed (open {d.Open});"; _s = 7; break;
            case 7: if (r.Now == Phase.Waiting) { if (r.Free && ++_w > 1 || ++_w > 6) Next($"didn't begin: free {r.Free} ready {r.Ready} watched {Watch(r)} door {d.OpenState:0} player {r.PlayerLocal:0.0} kill {p.KillTimer:0}"); else _s = 6; return; } _say += $" began{(r.Far == far ? "" : " AT THE WRONG END")};"; _w = 0; Stand(3); _s = 8; break;
            case 8: if (++_w < 3) return; _w = 0; Stand(-1.7f); _s = 9; break;
            case 9: if (r.Now == Phase.Running && !r.Stays) { if (++_w > 25) Next($"not over {_w} s after it was left"); return; } if (r.Stays) { Next(null); return; } _say += $" over {_w} s after leaving;"; _w = 0; Shut(); _s = 10; break;
            case 10: if (d.OpenState > 0 && ++_w < 6) { Shut(); return; } Stand(-1.7f); d.Use(a.Inventory); _s = 11; break;
            case 11: Next(r.Now == Phase.Over ? null : "began a second time"); break;
        }
        static bool Watch(EventRoom r) => r.Watched(r.ScpAt);
    }
}
