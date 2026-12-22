using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Net;
using ScpcbD.Player;
namespace ScpcbD.Game;

/// <summary>
/// Saving a co-op game (2026-12-20). Only the host saves - the host has the world and everyone's real inventory - as
/// "co-op &lt;seed&gt;", a save flagged IsCoop with one record per player who isn't the host: name, where they stood,
/// their state (as the save keeps the host's), their pockets by item id, and whether they were dead. The host continues
/// it from the lobby; a player who joins under a saved name gets their record back - where they were, what they carried,
/// how hurt they were. A player who leaves mid-game is kept the same way, so coming back (this session, or after a
/// save) puts them where they left off.
/// </summary>
public partial class GameRoot
{
    static readonly string[] CoopSkip = { "Noclip", "Playable", "ForceMove", "InvertMouse", "DropSpeed", "Sinking", "FallTimer", "KillTimer", "CurrSpeed", "PlayerSoundVolume", "CameraZoom", "LightBlink", "IsLocal", "Slot", "Spectating" };
    /// <summary>Players not in the game now (left, or in the save and not back yet), by name.</summary>
    readonly Dictionary<string, SaveData.CoopPlayer> _coopKept = new(System.StringComparer.OrdinalIgnoreCase);
    List<SaveData.CoopPlayer>? _coopLoad;
    bool _coopLoadTaken;

    /// <summary>The save's records, once this game is the host's (the load happens before the network's sorted out).</summary>
    void CoopSaveTick()
    {
        CoopSaveTestTick(); ElevTestTick();
        TakeCoopLoad();
    }

    /// <summary>The save's players, kept for when they join - before anyone's snapshot is made (user 2026-12-21: a player
    /// joining a continued game straight away came before this tick, was taken for someone new - a cell, a second
    /// leaflet, empty pockets - and their record waited for nothing).</summary>
    void TakeCoopLoad()
    {
        if (_coopLoadTaken || !CoopNet.IsHost) return;
        _coopLoadTaken = true;
        if (_coopLoad == null) return;
        foreach (var c in _coopLoad) _coopKept[CoopNet.KeyOf(c.Steam, c.Name)] = c;
        if (_coopLoad.Count > 0) GD.Print($"[net] co-op save: waiting for {string.Join(", ", _coopLoad.Select(c => c.Name))}");
    }

    /// <summary>Tests. Host --netsavetest: at 30 s Bob gets a pill and a gas mask and is hurt; at 36 s the game saves.
    /// Joiner --netleaveat=N: quits to the menu at frame N (the pause menu's QUIT TO MENU).</summary>
    void CoopSaveTestTick()
    {
        if (CoopNet.IsHost && CmdArgs.All.Contains("--netsavetest"))
        {
            var bob = _remotes.Values.FirstOrDefault(r => r.Pc?.Inv != null)?.Pc;
            if (_frames == 70 * 30 && bob?.Inv is { } bi)
            {
                Players.FocusOn(bob);
                foreach (var (n, t) in new[] { ("SCP-500-01", "scp500"), ("Gas Mask", "gasmask") }) { var it = _facility.SpawnItem(n, t, 0, 0, 0); it.GlobalPosition = bob.GlobalPosition; bi.PickItem(it); }
                Players.FocusOn(_player);
                bob.Injuries = 1.5f;
                GD.Print($"[net] savetest: Bob carries [{string.Join(",", bi.Slots.Where(x => x != null).Select(x => x!.Data.TempName))}], injuries 1.5, at {bob.GlobalPosition:0.0}");
            }
            if (_frames == 70 * 36) { SaveGame(); GD.Print($"[net] savetest: saved as \"{GameSettings.LaunchName}\""); }
        }
        // host --netquickload=N (test, with --netsavetest): F9 at frame N, once per run - everyone should load it too
        if (CoopNet.IsHost && !_netQuickLoaded && CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netquickload=")) is { } nq && _frames == int.Parse(nq[15..]))
        { _netQuickLoaded = true; GD.Print("[net] quickloadtest: F9"); QuickLoad(); return; }
        // joiner --netscreensave=N: a screen click (Euclid's save) at frame N, then F5 a second later
        if (CoopNet.IsClient && CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netscreensave=")) is { } ss)
        {
            int at = int.Parse(ss[16..]);
            // first out of the start room (no saving there): an ordinary corridor
            if (_frames == at - 140 && _facility.Layout.Rooms.FirstOrDefault(x => x.Template.Name == "room2" && x.Y == 0) is { } rr)
            { _player.Teleport(Units.FromBlitz(rr.X, 0.3f, rr.Z)); GD.Print($"[net] screensavetest: moved to {rr.Template.Name}"); }
            if (_frames == at) { GD.Print($"[net] screensavetest: screen click (difficulty {GameSettings.LaunchDifficulty})"); ScreenSelected(); }
            if (_frames == at + 60 || _frames == at + 130) GD.Print($"[net] screensavetest: message \"{Messages.Text}\"");
            if (_frames == at + 70) { GD.Print("[net] screensavetest: F5"); TrySave(); }
        }
        if (CoopNet.IsClient && CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netleaveat=")) is { } la && _frames == int.Parse(la[13..]))
        {
            GD.Print("[net] leavetest: quitting to the menu");
            PauseMenu.QuitToMenu(GetTree());
        }
    }

    static bool _netQuickLoaded;

    SaveData.CoopPlayer CoopRecord(PlayerController pc, string name, int slot) => new()
    {
        Name = name, Nav = ScpcbD.Game.NavWaypoints.OthersPacked(slot),
        Pos = new[] { pc.GlobalPosition.X, pc.GlobalPosition.Y, pc.GlobalPosition.Z }, Yaw = pc.YawDeg,
        Player = SaveData.Snap(pc, typeof(PlayerController), false, CoopSkip),
        Slots = pc.Inv?.Slots.Select(x => x?.Data.Id ?? -1).ToArray() ?? System.Array.Empty<int>(),
        Dead = pc.KillTimer < 0, DeathMsg = pc.DeathMsg ?? "",
        Annex = ScpcbD.Annex.AnnexAfflictions.Export(pc),
    };

    /// <summary>SaveGame (the host): everyone else, here or not.</summary>
    void CoopSaveInto(SaveData s)
    {
        s.IsCoop = true;
        var here = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var r in _remotes.Values)
        {
            if (r.Pc is not { } pc || !IsInstanceValid(pc)) continue;
            string name = CoopNet.I?.NameOf(r.Slot) ?? $"Player {r.Slot + 1}";
            var rec = CoopRecord(pc, name, r.Slot);
            rec.Steam = CoopNet.I?.SteamOf(r.Slot) ?? 0;
            here.Add(CoopNet.KeyOf(rec.Steam, name));
            s.Coop.Add(rec);
        }
        foreach (var (key, c) in _coopKept) if (!here.Contains(key)) s.Coop.Add(c);
        if (CoopNet.Log) GD.Print($"[net] co-op save \"{s.Name}\": {s.Coop.Count} other players ({string.Join(", ", s.Coop.Select(c => $"{c.Name}{(c.Dead ? " dead" : "")} [{c.Slots.Count(i => i >= 0)} items]"))})");
    }

    /// <summary>NetSnapshotJson: a returning player starts where they were.</summary>
    /// Over Steam the record is the account's whatever name they use now; a record with no account (an older save, or
    /// off Steam) still goes by name.
    SaveData.CoopPlayer? CoopRecordFor(int slot) => KeptKeyFor(slot) is { } k ? _coopKept[k] : null;

    string? KeptKeyFor(int slot)
    {
        TakeCoopLoad();
        if (CoopNet.I is not { } net) return null;
        if (_coopKept.ContainsKey(net.KeyOf(slot))) return net.KeyOf(slot);
        string name = net.NameOf(slot);
        return _coopKept.TryGetValue(name, out var c) && c.Steam == 0 ? name : null;
    }

    /// <summary>Where a new player starts: a cell of their own while the co-op intro's cells are still shut, else
    /// SCP-173's chamber.</summary>
    (Vector3 pos, float yaw)? SpawnSpot(int slot) => _events.IntroCell(slot) ?? StartChamber(slot);

    /// <summary>The co-op intro is over (EventSystem.IntroCoopOver): back to life if they died in it, and into
    /// SCP-173's chamber.</summary>
    void IntroRespawn(PlayerController p)
    {
        if (StartChamber(p.Slot) is not { } st) return;
        if (p.KillTimer < 0) RevivePlayer(p, "\u0001The test is over. You come to in SCP-173's chamber.");
        p.Teleport(st.pos, Mathf.DegToRad(st.yaw));
        p.Room = _facility.FindRoom("start");
    }

    /// <summary>Where a new player starts: SCP-173's chamber, as a game without the intro (side by side by slot).</summary>
    (Vector3 pos, float yaw)? StartChamber(int slot)
    {
        if (_facility.FindRoom("start") is not { } room) return null;
        const float RS = 8f / 2048f;
        var p = Units.FromBlitz(room.X + 3584 * RS, 704 * RS - 0.3f, room.Z + 1024 * RS);
        float yaw = _facility.Init.StartTurn;
        var b = Basis.FromEuler(new Vector3(0, Mathf.DegToRad(yaw), 0));
        return (p + b.X * (0.7f * (slot - 1)), yaw);
    }

    /// <summary>NetPeerReady (the host): their record back on their body here - state, pockets, death.</summary>
    void CoopRestore(PlayerController pc, string name, int slot)
    {
        if (KeptKeyFor(slot) is not { } key || !_coopKept.Remove(key, out var c)) return;
        c.Steam = CoopNet.I?.SteamOf(slot) ?? c.Steam;   // an older name-only record now belongs to this account
        if (c.Nav != "") CoopNet.I?.NavRestore(slot, c.Nav);   // their S-NAV global layer: to them, and to everyone
        SaveData.Apply(pc, typeof(PlayerController), false, c.Player);
        ScpcbD.Annex.AnnexAfflictions.Import(pc, c.Annex);
        pc.GlobalPosition = new Vector3(c.Pos[0], c.Pos[1], c.Pos[2]);
        int got = 0;
        if (pc.Inv is { } inv)
        {
            var byId = _facility.Items.Where(IsInstanceValid).GroupBy(i => i.Data.Id).ToDictionary(g => g.Key, g => g.First());
            for (int k = 0; k < c.Slots.Length && k < inv.Slots.Length; k++)
                if (c.Slots[k] >= 0 && byId.TryGetValue(c.Slots[k], out var it))
                {
                    it.Data.Picked = true; it.Visible = false; inv.Slots[k] = it; inv.Remember(it); got++;
                    foreach (var inner in Inventory.Contents(it.Data)) if (byId.TryGetValue(inner.Id, out var innerNode)) inv.Remember(innerNode);
                }
        }
        if (c.Dead) pc.Kill(c.DeathMsg == "" ? $"{name} died." : c.DeathMsg);
        GD.Print($"[net] {name} is back: {got} items{(c.Dead ? ", dead" : "")}, at {pc.GlobalPosition:0.0}");
    }
}
