using System.IO;
using System.Linq;
using Godot;
using ScpcbD.Net;
namespace ScpcbD.Game;

/// <summary>
/// Co-op: the game doesn't start until everyone has loaded it (user 2026-12-21). Everyone stays on CB's loading screen
/// - the bar going on from 80 % as the players come in, "WAITING ON OTHER PLAYERS - 1/3" where CB says "PRESS ANY KEY"
/// - and the game starts for all at once when the last one is in (no key to press in co-op). The host sends the game
/// out from its loading screen and counts the players in (JoinerReady, sent by each joiner from its own loading
/// screen); joiners wait on its word (EvHold). Three minutes at most, so a stalled load can't keep the rest waiting.
/// A player joining a game already under way is let in at once.
/// </summary>
public partial class GameRoot
{
    const byte EvHold = 25;
    const double HoldMax = 180;
    int _holdHave = 1, _holdWant = 1;
    bool _holdReleased;

    /// <summary>The host, on its loading screen: the game to the lobby, then wait till they're all in.</summary>
    async System.Threading.Tasks.Task HostWaitForAll(System.Func<int, System.Threading.Tasks.Task> frames)
    {
        CoopNet.Game = this; CoopNet.I!.SendGameToWaiting();
        double t0 = Time.GetTicksMsec() / 1000.0;
        int lastHave = -1;
        for (int f = 0; ; f++)
        {
            if (CoopNet.I is not { } net) break;
            int want = net.Members.Count, have = 1 + _remotes.Values.Count(r => r.Pc != null && IsInstanceValid(r.Pc));
            bool timeout = Time.GetTicksMsec() / 1000.0 - t0 > HoldMax;
            if (have >= want || timeout)
            {
                GD.Print($"[net] everyone's in ({have}/{want}{(timeout && have < want ? ", gave up waiting" : "")}): the game starts");
                SendHold(false, have, want);
                break;
            }
            ShowWaiting(have, want);
            // anyone ready a moment after the host started gets the game too (sent once only, a joiner whose ready came
            // late never had it, and everyone sat on the loading screen till the timeout)
            if (f % 30 == 0) net.SendGameToWaiting();
            if (f == 150 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--waitshot=")) is { } ws) GetViewport().GetTexture().GetImage().SavePng(ws[11..]);   // test
            if (have != lastHave || f % 30 == 0) { SendHold(true, have, want); lastHave = have; }
            await frames(1);
        }
    }

    /// <summary>A joiner, on its loading screen: tell the host we're loaded, then wait for its word.</summary>
    async System.Threading.Tasks.Task JoinerWaitForAll(System.Func<int, System.Threading.Tasks.Task> frames)
    {
        CoopNet.Game = this;   // the host's word (EvHold) comes to us from here on
        _netReadySent = true; CoopNet.I?.SendReady(); GD.Print("[net] loaded: telling the host");
        double t0 = Time.GetTicksMsec() / 1000.0;
        while (!_holdReleased && CoopNet.Active && Time.GetTicksMsec() / 1000.0 - t0 < HoldMax + 15)
        {
            ShowWaiting(_holdHave, _holdWant);
            await frames(1);
        }
        GD.Print("[net] the game starts");
    }

    void ShowWaiting(int have, int want)
    {
        if (_loadScreen == null) return;
        int pct = 80 + 19 * Mathf.Clamp(have, 0, want) / Mathf.Max(want, 1);
        if (_loadScreen.Percent != pct) _loadScreen.Percent = pct;
        _loadScreen.Waiting = $"WAITING ON OTHER PLAYERS - {have}/{want}";
    }

    void SendHold(bool on, int have, int want, int peer = 0)
    {
        using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
        w.Write(EvHold); w.Write(on); w.Write(have); w.Write(want); w.Flush();
        CoopNet.I?.SendEvent(ms.ToArray(), peer);
    }

    /// <summary>A joiner: the host's count, or its word to start.</summary>
    void OnHold(BinaryReader r)
    {
        bool on = r.ReadBoolean(); _holdHave = r.ReadInt32(); _holdWant = r.ReadInt32();
        if (!on) _holdReleased = true;
    }

    /// <summary>The host: a player who came into a game already under way goes straight in.</summary>
    void ReleaseLateJoiner(int peer) { if (!_loading) SendHold(false, 1, 1, peer); }
}
