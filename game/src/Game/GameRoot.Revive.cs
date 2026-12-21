using System.IO;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Net;
using ScpcbD.Player;
using ScpcbD.World;
namespace ScpcbD.Game;

/// <summary>
/// Network co-op revives (user 2026-12-20: "revive at a body with cure all scp items"): using SCP-500-01 or SCP-006
/// within reach of a dead teammate's body brings them back - alive, unhurt and cured - and uses the item up. The host
/// decides (every player's item use runs there); a revived joiner gets EvRevived and comes back on their own machine.
/// Living players near a body are told how; the dead see who could bring them back.
/// </summary>
public partial class GameRoot
{
    const byte EvRevived = 22;
    const float ReviveReach = 1.6f;   // metres from the user to the body (it's lying at their feet)

    static bool CureAllItem(string t) => t is "scp500" or "scp006";

    /// <summary>The dead teammate whose body is nearest <paramref name="user"/>, within reach.</summary>
    PlayerController? BodyNear(PlayerController user, float reach)
    {
        PlayerController? best = null; float bd = reach;
        foreach (var p in Players.All.Concat(_ghosts.Values))
        {
            if (p == user || !IsInstanceValid(p) || (p.KillTimer >= 0 && !_ghostDead.Contains(p))) continue;
            var d = p.GlobalPosition - user.GlobalPosition; d.Y *= 0.5f;
            if (d.Length() < bd) { bd = d.Length(); best = p; }
        }
        return best;
    }

    /// <summary>Inventory.ReviveUse (the host): true = the item went on a body.</summary>
    bool ReviveWith(Inventory inv, ItemNode item)
    {
        if (!CureAllItem(item.Data.TempName) || inv.Player.KillTimer < 0) return false;
        if (BodyNear(inv.Player, ReviveReach) is not { } body || _ghosts.ContainsValue(body)) return false;
        string who = NameOfPc(body), by = NameOfPc(inv.Player);
        Players.FocusOn(inv.Player);
        Messages.Show(item.Data.TempName == "scp500"
            ? $"You press the red pill between {who}'s lips. A long, rattling gasp - they're breathing."
            : $"You pour the water over {who}'s lips. Their eyes snap open.", 70 * 6);
        Players.FocusOn(_player);
        inv.RemoveItem(item);
        RevivePlayer(body, by);
        return true;
    }

    string NameOfPc(PlayerController p)
    {
        if (p == _player) return CoopNet.I?.NameOf(CoopNet.MySlot) ?? "the host";
        foreach (var r in _remotes.Values) if (r.Pc == p) return CoopNet.I?.NameOf(r.Slot) ?? "them";
        return "them";
    }

    /// <summary>Back to life: here, and on their own machine if they're a joiner.</summary>
    void RevivePlayer(PlayerController p, string by)
    {
        p.Revive();
        p.Infect = 0; p.Sanity = 0; p.Deaf = false; p.Stamina = 100;
        for (int i = 0; i < p.Scp1025State.Length; i++) p.Scp1025State[i] = 0;
        if (p == _player)
        {
            ScpcbD.Annex.AnnexEffects.CureAll(p);
            StopSpectating();
            Messages.Show($"Air floods your lungs. {by} brought you back.", 70 * 6);
        }
        else if (RemoteOf(p) is { } r)
        {
            _deadSent.Remove(r.Peer);
            using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
            w.Write(EvRevived); w.Write(by); w.Flush();
            CoopNet.I?.SendEvent(ms.ToArray(), r.Peer);
        }
        GD.Print($"[net] {NameOfPc(p)} revived by {by}");
    }

    /// <summary>The joiner: the host brought me back.</summary>
    void RevivedByHost(BinaryReader r)
    {
        string by = r.ReadString();
        _player.Revive();
        ScpcbD.Annex.AnnexEffects.CureAll(_player);
        _myDeathFromHost = false; _myDeathSent = false;
        StopSpectating();
        if (_pause is { Open: true }) _pause.Toggle();
        Input.MouseMode = Input.MouseModeEnum.Captured;
        // "\u0001..." is the whole message (the co-op intro's respawn)
        Messages.Show(by.StartsWith('\u0001') ? by[1..] : $"Air floods your lungs. {by} brought you back.", 70 * 6);
        GD.Print($"[net] revived by {by}");
    }

    /// <summary>--netrevivetest (the host): Bob's killed at 40 s (--nethurt); at 47 s Alice walks over and revives him
    /// with a pill; at 57 s Alice dies at his feet; at 62 s Bob's game uses a pill on her.</summary>
    void ReviveTestTick()
    {
        if (!CoopNet.IsHost || !CmdArgs.All.Contains("--netrevivetest")) return;
        var bob = _remotes.Values.FirstOrDefault(r => r.Pc != null)?.Pc;
        if (bob == null) return;
        ItemNode Pill() { var n = _facility.SpawnItem("SCP-500-01", "scp500", 0, 0, 0); n.GlobalPosition = _player.GlobalPosition; return n; }
        string Slots(PlayerController p) => string.Join(",", p.Inv?.Slots.Where(s => s != null).Select(s => s!.Data.TempName) ?? Enumerable.Empty<string>());
        if (_frames == 70 * 35 && bob.Inv is { } bi)
        {
            Players.FocusOn(bob); bi.PickItem(Pill()); bi.PickItem(_facility.SpawnItem("Gas Mask", "gasmask", 0, 0, 0)); Players.FocusOn(_player);
            GD.Print($"[net] revivetest: Bob carries [{Slots(bob)}]");
        }
        if (_frames == 70 * 45) GD.Print($"[net] revivetest: Bob's body still carries [{Slots(bob)}]; items on the floor near it: {_facility.Items.Count(i => IsInstanceValid(i) && i.Visible && i.GlobalPosition.DistanceTo(bob.GlobalPosition) < 1.5f)}");
        if (_frames == 70 * 46)
        {
            _player.GlobalPosition = bob.GlobalPosition + new Vector3(0.8f, 0.1f, 0);
            _inventory.LootBody(bob.BodyLoot);
            GD.Print($"[net] revivetest: Alice searched the body: Alice [{Slots(_player)}], Bob [{Slots(bob)}]");
        }
        if (_frames == 70 * 47)
        {
            var pill = _inventory.Slots.FirstOrDefault(s => s?.Data.TempName == "scp500") ?? Pill();
            GD.Print($"[net] revivetest: Alice beside Bob's body ({bob.KillTimer < 0}), holding a pill: {_inventory.Slots.Contains(pill)}");
            _inventory.SelectedItem = pill; _inventory.OnUsed();
            GD.Print($"[net] revivetest: Bob alive on the host: {bob.KillTimer >= 0}; pill gone: {!_inventory.Slots.Contains(pill)}");
        }
        if (_frames == 70 * 57) _player.Kill("Alice was killed in a test.");
        if (_frames == 70 * 62 && bob.Inv is { } binv)
        {
            Players.FocusOn(bob);
            binv.LootBody(_player.BodyLoot);
            GD.Print($"[net] revivetest: Bob searched Alice: Bob [{Slots(bob)}], Alice [{Slots(_player)}]");
            var pill = Pill(); binv.PickItem(pill);
            binv.SelectedItem = pill; binv.OnUsed(); Players.FocusOn(_player);
            GD.Print($"[net] revivetest: Alice alive: {_player.KillTimer >= 0}; spectating {Spectating}");
        }
    }

    PlayerController? _hintBody;

    /// <summary>The living, standing over a body: how to bring them back (once per body per death).</summary>
    void ReviveHintTick()
    {
        if (_player.KillTimer < 0) { _hintBody = null; return; }
        var b = BodyNear(_player, 2.2f);
        if (b == null || b == _hintBody) return;
        _hintBody = b;
        bool have = _inventory.Slots.Any(s => s != null && CureAllItem(s.Data.TempName));
        Messages.Show(have ? $"{GhostOrPcName(b)} is dead. Use SCP-500-01 or SCP-006 here to bring them back."
                           : $"{GhostOrPcName(b)} is dead. SCP-500-01 or SCP-006 could bring them back.", 70 * 6);
    }

    string GhostOrPcName(PlayerController p)
    {
        foreach (var (slot, g) in _ghosts) if (g == p) return CoopNet.I?.NameOf(slot) ?? "Your teammate";
        return NameOfPc(p);
    }
}
