using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Game;

public partial class GameRoot
{
    /// <summary>Player fields that aren't game state (debug/test switches, per-tick motion).</summary>
    static readonly string[] PlayerSkip = { "Noclip", "Playable", "ForceMove", "InvertMouse", "DropSpeed", "Sinking", "FallTimer", "KillTimer", "CurrSpeed", "PlayerSoundVolume", "CameraZoom", "LightBlink" };
    static readonly string[] NpcSkip = { "Speed" };
    double _playTime;
    ScreenViewer? _screens;

    /// <summary>Euclid (SAVEONSCREENS): clicking a readable screen saves.</summary>
    void ScreenSelected()
    {
        if (GameSettings.LaunchDifficulty != 1) return;
        if (SaveBlocked() is { } why) { Messages.Show(why, 70 * 4); return; }
        SaveGame();
        Sfx.Play2D(this, @"SFX\General\Save2.ogg");
        Messages.Show("Game progress saved.", 70 * 4);
    }
    bool _saveDeleted;

    /// <summary>KEY_SAVE (F5): the difficulty's save rule, then SaveGame.</summary>
    void TrySave()
    {
        if (GameSettings.LaunchDifficulty == 2) { Messages.Show("Saving is only done when you quit on Keter.", 70 * 4); return; }
        if (GameSettings.LaunchDifficulty == 1)
        {
            Messages.Show("Saving is only permitted on clickable monitors scattered throughout the facility.", 70 * 4);
            return;
        }
        if (SaveBlocked() is { } why) { Messages.Show(why, 70 * 4); return; }
        SaveGame();
        Sfx.Play2D(this, GameSettings.LaunchDifficulty == 1 ? @"SFX\General\Save2.ogg" : @"SFX\General\Save1.ogg");
        Messages.Show("Game progress saved.", 70 * 4);
    }

    string? SaveBlocked()
    {
        string rn = _facility.PlayerRoom?.Template.Name ?? "";
        float y = _player.GlobalPosition.Y / Units.BlitzToMeters;
        // dimension1499 too: CB has to carry you back out of it on load
        if (rn is "173" or "gatea" or "dimension1499" || (rn == "exit1" && y > 1040f * 8f / 2048f)) return "You cannot save in this location.";
        if (!_player.Playable || _player.KillTimer < 0 || Mathf.Abs(_player.DropSpeed) > 0.02f || !_events.CanSave) return "You cannot save at this moment.";
        return null;
    }

    public void SaveGame()
    {
        var s = new SaveData
        {
            Name = GameSettings.LaunchName, Seed = LastSeed ?? "", Difficulty = GameSettings.LaunchDifficulty, Intro = _intro,
            Date = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), PlayTime = _playTime,
            Room = _facility.PlayerRoom?.Template.Name ?? "",
            Pos = new[] { _player.GlobalPosition.X, _player.GlobalPosition.Y, _player.GlobalPosition.Z },
            Yaw = _player.YawDeg, Pitch = _player.PitchDeg,
            Player = SaveData.Snap(_player, typeof(PlayerController), false, PlayerSkip),
        };
        s.Statics = SaveData.Snap(null, typeof(WorldState), true);
        foreach (var kv in SaveData.Snap(null, typeof(Drinks), true)) s.Statics["Drinks." + kv.Key] = kv.Value;
        s.Statics["RemoteDoorOn"] = DoorNode.RemoteDoorOn.ToString();
        s.Statics["Achievements"] = Achievements.Serialize();
        if (Scp173 != null) { s.N173 = SaveData.Snap(Scp173, Scp173.GetType(), false, NpcSkip); s.N173["pos"] = Vec(Scp173.GlobalPosition); }
        if (Scp106 != null) { s.N106 = SaveData.Snap(Scp106, Scp106.GetType(), false, NpcSkip); s.N106["pos"] = Vec(Scp106.GlobalPosition); }

        foreach (var n in _facility.Items)
        {
            var d = n.Data;
            s.Items.Add(new SaveData.ItemSave
            {
                Id = d.Id, Template = d.Template.Name, TempName = d.TempName, Name = d.Name,
                X = d.X, Y = d.Y, Z = d.Z, Yaw = d.Yaw, State = d.State, State2 = d.State2,
                R = d.R, G = d.G, B = d.B, A = d.A, Picked = d.Picked, Hidden = d.Hidden || (!d.Picked && !n.Visible), UseInvImg2 = d.UseInvImg2,
                InvSlots = d.InvSlots, SecondInv = d.SecondInv.Take(d.InvSlots).Select(x => x?.Id ?? -1).ToArray(),
            });
        }
        s.Slots = _inventory.Slots.Select(x => x?.Data.Id ?? -1).ToArray();
        s.Selected = _inventory.SelectedItem?.Data.Id ?? -1;
        foreach (var dn in _facility.Doors)
            s.Doors.Add(new SaveData.DoorSave { Open = dn.Open, Locked = dn.Locked, AutoClose = dn.AutoClose, Timer = dn.Timer, TimerState = dn.TimerState });
        s.Events = _events.ExportEvents();
        s.Npcs = NpcSaves.Save(this, _events);
        s.MapW = _facility.MapFound.GetLength(0); s.MapH = _facility.MapFound.GetLength(1);
        var sb = new System.Text.StringBuilder();
        foreach (var f in _facility.MapFound) sb.Append(f ? '1' : '0');
        s.MapFound = sb.ToString();
        s.Write();
    }

    static string Vec(Vector3 v) => string.Join(";", new[] { v.X, v.Y, v.Z }.Select(f => f.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    static Vector3 Vec(string s) { var p = s.Split(';').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return new Vector3(p[0], p[1], p[2]); }

    /// <summary>LoadGame over the freshly generated map.</summary>
    void LoadSave(SaveData s)
    {
        _playTime = s.PlayTime;
        SaveData.Apply(_player, typeof(PlayerController), false, s.Player);
        _player.Teleport(new Vector3(s.Pos[0], s.Pos[1], s.Pos[2]), Mathf.DegToRad(s.Yaw));
        _player.PitchDeg = s.Pitch;
        SaveData.Apply(null, typeof(WorldState), true, s.Statics);
        SaveData.Apply(null, typeof(Drinks), true, s.Statics.Where(kv => kv.Key.StartsWith("Drinks.")).ToDictionary(kv => kv.Key[7..], kv => kv.Value));
        if (s.Statics.TryGetValue("RemoteDoorOn", out var rdo)) DoorNode.RemoteDoorOn = bool.Parse(rdo);
        if (s.Statics.TryGetValue("Achievements", out var ach)) Achievements.Deserialize(ach);
        if (Scp173 != null && s.N173.Count > 0) { SaveData.Apply(Scp173, Scp173.GetType(), false, s.N173); Scp173.GlobalPosition = Vec(s.N173["pos"]); Scp173.Velocity = Vector3.Zero; }
        if (Scp106 != null && s.N106.Count > 0) { SaveData.Apply(Scp106, Scp106.GetType(), false, s.N106); Scp106.GlobalPosition = Vec(s.N106["pos"]); }

        // items: keep the generated ones by id, drop the ones gone since, spawn the rest
        var byId = new System.Collections.Generic.Dictionary<int, ItemNode>();
        var have = _facility.Items.ToDictionary(n => n.Data.Id);
        var savedIds = s.Items.Select(i => i.Id).ToHashSet();
        foreach (var n in _facility.Items.ToList()) if (!savedIds.Contains(n.Data.Id)) _facility.RemoveItem(n);
        foreach (var i in s.Items)
        {
            if (!have.TryGetValue(i.Id, out var n))
                n = _facility.SpawnItem(i.Template, i.TempName, i.X, i.Y, i.Z, i.R, i.G, i.B, i.A);
            byId[i.Id] = n;
            var d = n.Data;
            d.Name = i.Name; d.X = i.X; d.Y = i.Y; d.Z = i.Z; d.Yaw = i.Yaw; d.State = i.State; d.State2 = i.State2;
            d.R = i.R; d.G = i.G; d.B = i.B; d.A = i.A; d.Picked = i.Picked; d.Hidden = i.Hidden; d.UseInvImg2 = i.UseInvImg2;
            d.InvSlots = i.InvSlots;
            n.SyncFromData();
            n.Visible = !i.Picked && !i.Hidden;
        }
        foreach (var i in s.Items)
        {
            var d = byId[i.Id].Data;
            for (int k = 0; k < d.SecondInv.Length; k++)
                d.SecondInv[k] = k < i.SecondInv.Length && byId.TryGetValue(i.SecondInv[k], out var c) ? c.Data : null;
        }
        for (int k = 0; k < _inventory.Slots.Length; k++)
            _inventory.Slots[k] = k < s.Slots.Length && byId.TryGetValue(s.Slots[k], out var n) ? n : null;
        _inventory.SelectedItem = byId.TryGetValue(s.Selected, out var sel) ? sel : null;

        for (int k = 0; k < s.Doors.Count && k < _facility.Doors.Count; k++)
        {
            var (dn, ds) = (_facility.Doors[k], s.Doors[k]);
            dn.Locked = ds.Locked; dn.AutoClose = ds.AutoClose; dn.Timer = ds.Timer; dn.TimerState = ds.TimerState;
            if (ds.Open && !dn.Open) dn.SnapOpen();
            else if (!ds.Open && (dn.Open || dn.OpenState > 0)) dn.SnapClosed();
        }
        _events.ImportEvents(s.Events);
        NpcSaves.Load(this, _events, s.Npcs);
        if (s.MapW == _facility.MapFound.GetLength(0) && s.MapH == _facility.MapFound.GetLength(1) && s.MapFound.Length == s.MapW * s.MapH)
            for (int x = 0, k = 0; x < s.MapW; x++)
                for (int z = 0; z < s.MapH; z++, k++) _facility.MapFound[x, z] = s.MapFound[k] == '1';
        Messages.Show("Game loaded.", 70 * 3);
    }

    string SaveTestSummary() =>
        $"pos {(_player.GlobalPosition / Units.BlitzToMeters).ToString("0.0")} yaw {_player.YawDeg:0} inv [{string.Join(",", _inventory.Slots.Where(x => x != null).Select(x => x!.Data.Name))}] " +
        $"injuries {_player.Injuries:0.0} blood {_player.Bloodloss:0} blur {Drinks.BlurTimer:0} mtf {WorldState.MtfTimer:0} open doors {_facility.Doors.Count(d => d.Open)} " +
        $"items {_facility.Items.Count} events {_events.ExportEvents().Count} 173 {(Scp173 != null ? (Scp173.GlobalPosition / Units.BlitzToMeters).ToString("0.0") : "-")} 106 state {Scp106?.State:0} found {_facility.MapFound.Cast<bool>().Count(b => b)} npcs [{string.Join(",", NpcSaves.Save(this, _events).GroupBy(n => n.Type.Split('.').Last()).Select(g => $"{g.Key}:{g.Count()}/{g.Count(x => x.Owners.Count > 0)}owned"))}]";

    /// <summary>Keter (SAVEONQUIT + permadeath): dying deletes the save.</summary>
    void UpdatePermadeath()
    {
        if (GameSettings.LaunchDifficulty == 2 && _player.KillTimer < 0 && !_saveDeleted)
        {
            _saveDeleted = true;
            SaveData.Delete(GameSettings.LaunchName);
        }
    }

    /// <summary>Quitting from the pause menu: Keter saves here (and only here).</summary>
    public void OnQuit()
    {
        if (GameSettings.LaunchDifficulty == 2 && _player.KillTimer >= 0 && SaveBlocked() == null) SaveGame();
    }
}
