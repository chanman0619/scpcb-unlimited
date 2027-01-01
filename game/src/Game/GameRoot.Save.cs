using System.Collections.Generic;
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
        // co-op Euclid (user 2026-12-21): any player saves from a screen - a joiner asks the host, which has the world
        if (ScpcbD.Net.CoopNet.IsClient) { CoopAskSave(); return; }
        if (SaveBlocked() is { } why) { Messages.Show(why, 70 * 4); return; }
        SaveGame();
        Sfx.Play2D(this, @"SFX\General\Save2.ogg");
        Messages.Show("Game progress saved.", 70 * 4);
    }
    bool _saveDeleted, _reloading;

    /// <summary>Quick load (F9 by default): this game's save, as LOAD GAME would open it.</summary>
    void QuickLoad()
    {
        if (ScpcbD.Net.CoopNet.IsClient) { Messages.Show("Only the host can load the game.", 70 * 4); return; }
        if (GameSettings.LaunchDifficulty == 3 || !HasOwnSave(out var path)) { Messages.Show("No saves found.", 70 * 4); return; }
        _reloading = true; ScpcbD.Net.CoopNet.I?.HostReloading(CoopHeader(path));
        GameSettings.LaunchLoad = path;
        GameSettings.Launch = true;
        LastSeed = null;
        GetTree().Paused = false; ScpcbD.Core.Menus.Reset();
        GetTree().ReloadCurrentScene();
    }

    /// <summary>This run's own save: same name AND same seed (user 2026-12-12: a run that hadn't saved loaded an older
    /// save of the same name from a different seed).</summary>
    bool HasOwnSave(out string path)
    {
        path = SaveData.PathFor(GameSettings.LaunchName);
        if (GameSettings.LaunchDifficulty == 3) return false;   // Chaos: never a save to go back to
        SaveData.Flush();
        return FileAccess.FileExists(path) && SaveData.Read(path) is { } save && ((LastSeed ?? "") == "" || save.Seed == LastSeed);
    }

    /// <summary>Chaos never writes a save, but should one of this name be a Chaos run, it goes; another difficulty's
    /// save that happens to share the name is left alone.</summary>
    static void DeleteChaosSave()
    {
        string path = SaveData.PathFor(GameSettings.LaunchName);
        SaveData.Flush();
        if (FileAccess.FileExists(path) && SaveData.Read(path) is { Difficulty: 3, Cleared: false }) SaveData.Delete(GameSettings.LaunchName);
    }

    bool _savingCleared, _beaten;
    int _ngPlus;

    /// <summary>The ending (EndingScreen, once): the run is beaten - its save is written as cleared, for NEW GAME+ (every
    /// difficulty, Chaos included: a beaten Chaos run is kept).</summary>
    void MarkBeaten()
    {
        if (_beaten) return;
        _beaten = true;
        try { _savingCleared = true; SaveGame(); SaveData.Flush(); }
        catch (System.Exception ex) { GD.PrintErr($"cleared save: {ex.Message}"); }
        finally { _savingCleared = false; }
        GD.Print($"run beaten on {ScpcbD.Core.Difficulty.Name(GameSettings.LaunchDifficulty)} (NG+{_ngPlus}): saved as cleared");
    }

    /// <summary>NEW GAME+: the cleared save's inventory into the new run's pockets (battery charge and the like kept).</summary>
    void StartNewGamePlus(string path)
    {
        if (SaveData.Read(path) is not { } sd) return;
        _ngPlus = sd.NewGamePlus + 1;
        // the achievements earned so far come along (user 2026-12-18)
        if (sd.Statics.TryGetValue("Achievements", out var ach)) Achievements.Deserialize(ach);
        var byId = sd.Items.ToDictionary(i => i.Id);
        var b = _player.GlobalPosition / Units.BlitzToMeters;
        for (int k = 0; k < sd.Slots.Length && k < _inventory.Slots.Length; k++)
        {
            if (!byId.TryGetValue(sd.Slots[k], out var it)) continue;
            var item = _facility.SpawnItem(it.Name, it.TempName, b.X, b.Y, -b.Z);
            item.Data.Picked = true; item.Visible = false;
            item.Data.State = it.State; item.Data.State2 = it.State2;
            _inventory.Slots[k] = item;
        }
        GD.Print($"ng+: {ScpcbD.Core.Difficulty.Name(GameSettings.LaunchDifficulty)} cycle {_ngPlus}, items {string.Join(",", _inventory.Slots.Where(x => x != null).Select(x => x!.Data.TempName))}, achievements {Achievements.Count}");
        Messages.Show($"New Game+{(_ngPlus > 1 ? " " + _ngPlus : "")}: {ScpcbD.Core.Difficulty.Name(GameSettings.LaunchDifficulty)}. You still have what you escaped with.", 70 * 6);
    }

    /// <summary>Death menu's LOAD GAME.</summary>
    void LoadOwnSave()
    {
        if (ScpcbD.Net.CoopNet.IsClient || !HasOwnSave(out var path)) return;
        _reloading = true; ScpcbD.Net.CoopNet.I?.HostReloading(CoopHeader(path));
        GameSettings.LaunchLoad = path;
        GameSettings.Launch = true;
        LastSeed = null;
        GetTree().Paused = false; ScpcbD.Core.Menus.Reset();
        GetTree().ReloadCurrentScene();
    }

    /// <summary>KEY_SAVE (F5): the difficulty's save rule, then SaveGame.</summary>
    void TrySave()
    {
        // co-op rules (user 2026-12-21): Safe - only the host saves, at any time; Euclid - anyone, from a screen;
        // Keter - only the host quitting saves; Chaos - no saving
        if (ScpcbD.Net.CoopNet.IsClient && GameSettings.LaunchDifficulty == 0) { Messages.Show("Only the host can save a co-op game on Safe.", 70 * 4); return; }
        if (GameSettings.LaunchDifficulty == 2 && ScpcbD.Net.CoopNet.Active) { Messages.Show("On Keter the game is saved when the host quits.", 70 * 4); return; }
        if (GameSettings.LaunchDifficulty == 2) { Messages.Show("Saving is only done when you quit on Keter.", 70 * 4); return; }
        if (GameSettings.LaunchDifficulty == 3) { Messages.Show("There is no saving on Chaos: one run, start to finish.", 70 * 4); return; }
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

    string? SaveBlocked(PlayerController? who = null)
    {
        var pl = who ?? _player; if (ScpcbD.Annex.Scp196.Ending) return "The clock on the screen says it's tomorrow. It won't save.";
        string rn = (who == null ? _facility.PlayerRoom : who.Room)?.Template.Name ?? "";
        float y = pl.GlobalPosition.Y / Units.BlitzToMeters;
        // dimension1499 too: CB has to carry you back out of it on load
        if (rn is "173" or "gatea" or "dimension1499" || (rn == "exit1" && y > 1040f * 8f / 2048f)) return "You cannot save in this location.";
        if (!pl.Playable || pl.KillTimer < 0 || Mathf.Abs(pl.DropSpeed) > 0.02f || !_events.CanSave) return "You cannot save at this moment.";
        return null;
    }

    public void SaveGame() { long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); SaveGameNow(); double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; if (ms > 5) GD.Print($"save: {ms:0} ms"); }
    void SaveGameNow()
    {
        if (ScpcbD.Net.CoopNet.IsClient && !_snapshotOnly) return;   // co-op: only the host saves (it has the world)
        // a co-op game's save is "co-op <seed>"
        if (ScpcbD.Net.CoopNet.IsHost && !_snapshotOnly && GameSettings.LaunchName == "coop") GameSettings.LaunchName = "co-op " + (LastSeed ?? "");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        double Lap() { double t = sw.Elapsed.TotalMilliseconds; sw.Restart(); return t; }
        var s = new SaveData
        {
            Name = GameSettings.LaunchName, Seed = LastSeed ?? "", Difficulty = GameSettings.LaunchDifficulty, Intro = _intro,
            Date = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), PlayTime = _playTime,
            Room = _facility.PlayerRoom?.Template.Name ?? "", RoomIndex = _facility.PlayerRoom?.Index ?? -1,
            Pos = new[] { _player.GlobalPosition.X, _player.GlobalPosition.Y, _player.GlobalPosition.Z },
            Yaw = _player.YawDeg, Pitch = _player.PitchDeg,
            Player = SaveData.Snap(_player, typeof(PlayerController), false, PlayerSkip),
        };
        s.Statics = SaveData.Snap(null, typeof(WorldState), true);
        foreach (var kv in SaveData.Snap(null, typeof(Drinks), true)) s.Statics["Drinks." + kv.Key] = kv.Value;
        s.Statics["RemoteDoorOn"] = DoorNode.RemoteDoorOn.ToString();
        s.Statics["Tram"] = ScpcbD.World.TramNetwork.Save(); s.Statics["Shafts"] = ScpcbD.World.Shafts.Save();
        s.Statics["NavWp"] = ScpcbD.Game.NavWaypoints.SaveLocal();
        s.Statics["NavInk"] = ScpcbD.Game.NavWaypoints.SaveLocalInk();
        // the S-NAV global map is kept in co-op saves only (user 2026-12-21): the host's own layer here, the others' in
        // their co-op records (CoopSaveInto)
        if (ScpcbD.Net.CoopNet.IsHost) s.Statics["NavGlobal"] = ScpcbD.Game.NavWaypoints.MineGlobal();
        if (CmdArgs.All.Contains("--savetiming")) GD.Print($"save timing: statics {sw.Elapsed.TotalMilliseconds:0} ms");
        if (ScpcbD.Annex.Annex.Current is { } ax) { ax.SaveAfflictions(s.Statics); ax.SaveState(s.Statics); }   // what the annex SCPs have done to you
        if (CmdArgs.All.Contains("--savetiming")) GD.Print($"save timing: +annex {sw.Elapsed.TotalMilliseconds:0} ms");
        s.Statics["Achievements"] = Achievements.Serialize();
        s.Statics["DocsFound"] = ScpcbD.Player.DocCollection.Save();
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
            s.Doors.Add(new SaveData.DoorSave { Open = dn.Open, Locked = dn.Locked, AutoClose = dn.AutoClose, Timer = dn.Timer, TimerState = dn.TimerState, Gone = dn.Gone, Stuck = dn.Stuck });
        var lv = new System.Collections.Generic.List<float>();
        foreach (var l in _facility.Levers)
            if (IsInstanceValid(l)) { var p = l.GlobalPosition; lv.AddRange(new[] { p.X, p.Y, p.Z, l.Pitch }); }
        s.Levers = lv.ToArray();
        double tBase = Lap();
        s.Events = _events.ExportEvents();
        double tEv = Lap();
        s.Npcs = NpcSaves.Save(this, _events); if (CmdArgs.All.Contains("--savetiming")) GD.Print($"save timing: npc fields {sw.Elapsed.TotalMilliseconds:0} ms");
        s.Statics["PackItems"] = NpcSaves.PackedIds(this);
        double tNpc = Lap();
        foreach (var dc in ScpcbD.World.CbDecal.Live)
        {
            if (!IsInstanceValid(dc) || dc.IsQueuedForDeletion() || dc.GetParent() is not { } par) continue;
            if (InAnnexTree(par)) continue;   // the annex rebuilds its own from the seed
            var lp = dc.Position / Units.BlitzToMeters;
            s.Decals.Add(new SaveData.DecalSave
            {
                Parent = par == this ? "" : GetPathTo(par).ToString(), Id = dc.Id, Multiply = dc.Multiply,
                X = lp.X, Y = lp.Y, Z = -lp.Z, Pitch = dc.Pitch, Yaw = dc.Yaw, Roll = dc.Roll,
                Size = dc.Size, MaxSize = dc.MaxSize, SizeChange = dc.SizeChange, Alpha = dc.Alpha, AlphaChange = dc.AlphaChange, Timer = dc.Timer, Lifetime = dc.Lifetime,
            });
        }
        s.MapW = _facility.MapFound.GetLength(0); s.MapH = _facility.MapFound.GetLength(1);
        s.PopClassD = ScpcbD.World.Npcs.Population.ClassDCount; s.PopGuards = ScpcbD.World.Npcs.Population.GuardCount; s.PopScientists = ScpcbD.World.Npcs.Population.ScientistCount;
        s.Margin = ScpcbD.Sim.Map.MapGenerator.MarginW; s.Hubs = !ScpcbD.Sim.Map.MapGenerator.NoTramHubs; s.Layout = ScpcbD.Sim.Map.MapGenerator.LayoutVersion;
        var sb = new System.Text.StringBuilder();
        foreach (var f in _facility.MapFound) sb.Append(f ? '1' : '0');
        s.MapFound = sb.ToString();
        double tMap = Lap();
        s.Cleared = _savingCleared; s.NewGamePlus = _ngPlus;
        if (_snapshotOnly) { _snapshot = s; return; }   // co-op: the state for a joining player, not written
        if (ScpcbD.Net.CoopNet.IsHost) CoopSaveInto(s);
        s.Write();
        if (CmdArgs.All.Any(a => a.StartsWith("--savetest=")))
        {
            string full = NpcSaves.PackedIds(this, true); GD.Print($"save: packs {(full == s.Statics["PackItems"] ? "ok" : "DIFFERENT")} ({full.Split(',').Length} items)");
            int deep = NpcSaves.AllDeep(this).Count;
            if (deep != s.Npcs.Count) GD.PrintErr($"save: NPC scan found {s.Npcs.Count} but the full tree has {deep}: an NPC is parented deeper than two levels");
        }
        if (CmdArgs.All.Contains("--savetiming") || CmdArgs.All.Any(a => a.StartsWith("--savetest=")))
            GD.Print($"save timing: base {tBase:0.0} events {tEv:0.0} npcs {tNpc:0.0} ({s.Npcs.Count}) map {tMap:0.0} write {Lap():0.0} ms");
    }

    bool _snapshotOnly;
    SaveData? _snapshot;
    /// <summary>The whole game as a save, in memory (co-op: what a joining player loads).</summary>
    public SaveData BuildSnapshot()
    {
        _snapshotOnly = true;
        try { SaveGame(); } finally { _snapshotOnly = false; }
        return _snapshot!;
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
        // the room the player was in: loaded deep in Storage Area 6's tunnels no room was found from the position, so
        // room3storage's event never ran (the 939s froze, the section levers did nothing; user report 2026-12-16).
        // Older saves only have the room's name: the nearest room of that name.
        var rooms = _facility.Layout.Rooms;
        var savedRoom = s.RoomIndex >= 0 ? rooms.FirstOrDefault(r => r.Index == s.RoomIndex && r.Template.Name == s.Room) : null;
        if (savedRoom == null && s.Room != "")
        {
            var pb = new Vector3(s.Pos[0], s.Pos[1], -s.Pos[2]) / Units.BlitzToMeters;
            savedRoom = rooms.Where(r => r.Template.Name == s.Room).OrderBy(r => new Vector2(r.X - pb.X, r.Z - pb.Z).Length()).FirstOrDefault();
        }
        if (savedRoom != null) _facility.PlayerRoom = savedRoom;
        SaveData.Apply(null, typeof(WorldState), true, s.Statics);
        SaveData.Apply(null, typeof(Drinks), true, s.Statics.Where(kv => kv.Key.StartsWith("Drinks.")).ToDictionary(kv => kv.Key[7..], kv => kv.Value));
        if (ScpcbD.Annex.Annex.Current is { } ax) { ax.LoadAfflictions(s.Statics); ax.LoadState(s.Statics); }
        if (s.Statics.TryGetValue("RemoteDoorOn", out var rdo)) DoorNode.RemoteDoorOn = bool.Parse(rdo);
        ScpcbD.World.Shafts.Load(s.Statics.TryGetValue("Shafts", out var shaftText) ? shaftText : "");
        if (s.Statics.TryGetValue("Tram", out var tram)) ScpcbD.World.TramNetwork.Load(tram); else ScpcbD.World.TramNetwork.Reset();
        if (s.Statics.TryGetValue("NavWp", out var navWp)) ScpcbD.Game.NavWaypoints.Load(navWp); else ScpcbD.Game.NavWaypoints.Reset();
        if (s.Statics.TryGetValue("NavInk", out var navInk)) ScpcbD.Game.NavWaypoints.LoadInk(navInk); else ScpcbD.Game.NavWaypoints.Strokes.Clear();
        if (s.IsCoop && s.Statics.TryGetValue("NavGlobal", out var navG))
        {
            ScpcbD.Game.NavWaypoints.SetMineGlobal(navG);
            GD.Print($"[net] co-op save: my S-NAV global layer back ({navG.Length} chars), {s.Coop.Count(c => c.Nav != "")} other players' kept for when they join");
        }
        if (s.Statics.TryGetValue("Achievements", out var ach)) Achievements.Deserialize(ach);
        if (s.Statics.TryGetValue("DocsFound", out var docs)) ScpcbD.Player.DocCollection.Load(docs); else ScpcbD.Player.DocCollection.Reset();
        Achievements.MergeKept();   // and everything earned since that save, in this playthrough
        if (Scp173 != null && s.N173.Count > 0) { SaveData.Apply(Scp173, Scp173.GetType(), false, s.N173); Scp173.GlobalPosition = Vec(s.N173["pos"]); Scp173.Velocity = Vector3.Zero; }
        if (Scp106 != null && s.N106.Count > 0) { SaveData.Apply(Scp106, Scp106.GetType(), false, s.N106); Scp106.GlobalPosition = Vec(s.N106["pos"]);
            // a save from before v0.20 didn't say he was out after an NPC, only that it wasn't the player
            if (!s.N106.ContainsKey("OutForNpc") && Scp106.State <= 0 && !Scp106.ChasesPlayer && !Scp106.Idle && s.Room is not ("pocketdimension" or "gatea")) Scp106.OutForNpc = true; }

        // items: keep the generated ones by id, drop the ones gone since, spawn the rest
        var byId = new System.Collections.Generic.Dictionary<int, ItemNode>();
        var have = _facility.Items.ToDictionary(n => n.Data.Id);
        var savedIds = s.Items.Select(i => i.Id).ToHashSet();
        foreach (var n in _facility.Items.ToList()) if (!savedIds.Contains(n.Data.Id)) _facility.RemoveItem(n);
        if (s.Items.Count > 0) _facility.ItemFactory.Reserve(s.Items.Max(i => i.Id));
        foreach (var i in s.Items)
        {
            // the same id in this build can be a different item (a newer build spawns things in another order): only
            // reuse it when it is the same kind, else it took the other's name and place (user 2026-12-17: SCP-068's box
            // key and its document came back swapped)
            if (have.TryGetValue(i.Id, out var n) && (n.Data.Template.Name != i.Template || n.Data.TempName != i.TempName))
            {
                _facility.RemoveItem(n);
                have.Remove(i.Id);
                n = null;
            }
            if (n == null)
            {
                // run-time templates (SCP-105's Polaroids are named for their place) are made again; an item whose
                // template is gone is left out rather than the whole load failing (2026-12-17: a Polaroid broke test 21)
                if (ScpcbD.Sim.Items.ItemTemplates.Find(i.Template, i.TempName) == null) ScpcbD.Annex.AnnexIris105.RestoreTemplate(i.Template, i.TempName);
                if (ScpcbD.Sim.Items.ItemTemplates.Find(i.Template, i.TempName) == null) { GD.PushWarning($"load: no item template '{i.Template}' ({i.TempName}), item left out"); continue; }
                n = _facility.SpawnItem(i.Template, i.TempName, i.X, i.Y, i.Z, i.R, i.G, i.B, i.A);
                // its saved id, not a new one (2026-12-21): a co-op save's other players' pockets and the joiners' copies of
                // the world name items by id, and an item picked up during play came back as a stranger
                n.Data.Id = i.Id;
            }
            byId[i.Id] = n;
            var d = n.Data;
            d.Name = i.Name; d.X = i.X; d.Y = i.Y; d.Z = i.Z; d.Yaw = i.Yaw; d.State = i.State; d.State2 = i.State2;
            d.R = i.R; d.G = i.G; d.B = i.B; d.A = i.A; d.Picked = i.Picked; d.Hidden = i.Hidden; d.UseInvImg2 = i.UseInvImg2;
            d.InvSlots = i.InvSlots;
            d.EnsureSlots();
            n.SyncFromData();
            n.Visible = !i.Picked && !i.Hidden;
        }
        foreach (var i in s.Items)
        {
            if (!byId.TryGetValue(i.Id, out var it)) continue;   // left out above (no template): the load used to hang here
            var d = it.Data;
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
            if (ds.Gone) dn.Dissolve();
            else if (ds.Stuck == true) { dn.Wreck(); dn.SnapOpen(); }
        }
        // (saves from before v0.32.3 don't say which doors are wrecked, and an event room used to shut the wrecked one at its end: locked for good, user
        // 2027-01-01. Nothing else locks those but SCP-079 for a while and SCP-170's seals)
        if (ScpcbD.Annex.Annex.Current is { } axw)
        {
            string held = "|" + s.Statics.GetValueOrDefault("Annex.079.locked", "") + "|", glued = "," + s.Statics.GetValueOrDefault("Annex170.live.doors", "").Replace(';', ',').Replace('|', ',') + ",";
            foreach (var er in axw.EventRooms) foreach (bool far in new[] { false, true })
                if (er.DoorAt(far) is { } ed && _facility.Doors.IndexOf(ed) is >= 0 and var ei && ei < s.Doors.Count && s.Doors[ei] is { Stuck: null, Locked: true } && !ed.Data.Locked && !held.Contains($"|{ei}|") && !glued.Contains($",{ei},"))
                { ed.Wreck(); ed.SnapOpen(); GD.Print($"load: wrecked door {ei} of SCP-{er.Scp}'s event room stands open again"); }
        }
        RestoreLevers(s.Levers);
        _events.ImportEvents(s.Events);
        NpcSaves.Load(this, _events, s.Npcs, s.Layout, byId, _facility.RemoveItem);
        ScpcbD.Annex.Annex.Current?.LoadPeople(s.Statics, byId);   // the annex's people who are kept, now the items and everyone else are back
        DropOrphanedPackItems(s, byId);
        // decals: the saved ones in place of the freshly made map's (older saves have none: keep the map's)
        if (s.Decals.Count > 0)
        {
            foreach (var dc in ScpcbD.World.CbDecal.Live.ToList()) if (!(IsInstanceValid(dc) && dc.GetParent() is { } dp && InAnnexTree(dp))) dc.QueueFree();
            foreach (var ds in s.Decals)
            {
                // the annex's decals come back with its rebuilt modules; older saves had them too, and every load added
                // a copy (user's test20 save: 5 of each annex blood decal after 4 loads, 2026-12-17)
                if (ds.Parent == "Annex" || ds.Parent.StartsWith("Annex/")) continue;
                Node par = ds.Parent == "" ? this : GetNodeOrNull(ds.Parent) ?? this;
                var dc = ScpcbD.World.Decals.Spawn(par, ds.Id, new Vector3(ds.X, ds.Y, ds.Z), ds.Pitch, ds.Yaw, ds.Roll, ds.Size, ds.Alpha, ds.Multiply);
                if (dc == null) continue;
                dc.MaxSize = ds.MaxSize; dc.SizeChange = ds.SizeChange; dc.AlphaChange = ds.AlphaChange; dc.Timer = ds.Timer; dc.Lifetime = ds.Lifetime;
            }
        }
        if (s.MapW == _facility.MapFound.GetLength(0) && s.MapH == _facility.MapFound.GetLength(1) && s.MapFound.Length == s.MapW * s.MapH)
            for (int x = 0, k = 0; x < s.MapW; x++)
                for (int z = 0; z < s.MapH; z++, k++) _facility.MapFound[x, z] = s.MapFound[k] == '1';
        Messages.Show("Game loaded.", 70 * 3);
    }

    /// <summary>
    /// After a load: pack items no NPC took back. The annex's people aren't saved (their modules rebuild them with
    /// a fresh loadout), so their saved pack items had no owner; saves from before 2026-12-17 kept no packs at all,
    /// and every load left each guard's and MTF unit's old P90 and magazine behind as hidden items while it made new
    /// ones (user's test20 save: +60 items and +300 nodes per load, fps 48 -> 20 over a dozen loads in one window).
    /// </summary>
    /// <summary>Each saved lever handle back on the lever nearest where it was (within 10 cm).</summary>
    void RestoreLevers(float[] lv)
    {
        int n = 0;
        for (int k = 0; k + 3 < lv.Length; k += 4)
        {
            var at = new Vector3(lv[k], lv[k + 1], lv[k + 2]);
            ScpcbD.World.LeverNode? best = null; float bd = 0.1f;
            foreach (var l in _facility.Levers)
                if (IsInstanceValid(l) && l.GlobalPosition.DistanceTo(at) is var d && d < bd) { bd = d; best = l; }
            if (best == null) continue;
            best.Pitch = lv[k + 3]; best.Refresh(); n++;
        }
        if (lv.Length > 0) GD.Print($"[load] levers restored {n}/{lv.Length / 4}");
    }

    void DropOrphanedPackItems(SaveData s, System.Collections.Generic.Dictionary<int, ItemNode> byId)
    {
        var owned = new System.Collections.Generic.HashSet<ItemNode>(GetTree().Root.FindChildren("*", "", true, false)
            .OfType<ScpcbD.World.Npcs.ILootable>().SelectMany(l => l.LootPack));
        foreach (var it in _inventory.Slots) if (it != null) owned.Add(it);
        foreach (var it in _facility.Items) foreach (var c in it.Data.SecondInv) if (c != null) owned.UnionWith(_facility.Items.Where(x => x.Data == c));
        System.Collections.Generic.IEnumerable<ItemNode> gone;
        if (s.Statics.TryGetValue("PackItems", out var packed))
        {
            var ids = packed.Split(',', System.StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToHashSet();
            gone = byId.Where(kv => ids.Contains(kv.Key) && !owned.Contains(kv.Value)).Select(kv => kv.Value);
        }
        else   // older save: hidden guns and magazines nobody holds (only NPC loadouts make picked-up guns)
            gone = _facility.Items.Where(i => i.Data.Picked && !owned.Contains(i) && (ScpcbD.World.Guns.IsGun(i.Data.TempName) || ScpcbD.World.Guns.IsMag(i.Data.TempName)));
        var list = gone.Distinct().ToList();
        // the annex's people get their guns afresh; anything else they had picked up (a room's keycard) goes back where it lay
        foreach (var it in list.Where(i => !ScpcbD.World.Guns.IsGun(i.Data.TempName) && !ScpcbD.World.Guns.IsMag(i.Data.TempName)).ToList())
        {
            list.Remove(it);
            it.Data.Picked = false; it.Data.Dropped = 0; it.Visible = !it.Data.Hidden;
            GD.Print($"load: {it.Data.Name} put back where it was picked up");
        }
        foreach (var it in list) _facility.RemoveItem(it);
        if (list.Count > 0) GD.Print($"load: dropped {list.Count} pack items no one holds ({string.Join(", ", list.GroupBy(i => i.Data.TempName).Select(g => $"{g.Key} x{g.Count()}"))})");
    }

    bool InAnnexTree(Node n)
    {
        for (var p = n; p != null && p != this; p = p.GetParent()) if (p is ScpcbD.Annex.Annex) return true;
        return false;
    }

    string SaveTestSummary() =>
        $"pos {(_player.GlobalPosition / Units.BlitzToMeters).ToString("0.0")} yaw {_player.YawDeg:0} inv [{string.Join(",", _inventory.Slots.Where(x => x != null).Select(x => x!.Data.Name))}] " +
        $"injuries {_player.Injuries:0.0} blood {_player.Bloodloss:0} blur {Drinks.BlurTimer:0} mtf {WorldState.MtfTimer:0} open doors {_facility.Doors.Count(d => d.Open)} " +
        $"decals {ScpcbD.World.CbDecal.Live.Count(d => !d.IsQueuedForDeletion())} (id0 {ScpcbD.World.CbDecal.Live.Count(d => d.Id == 0 && !d.IsQueuedForDeletion())}, sum {ScpcbD.World.CbDecal.Live.Where(d => !d.IsQueuedForDeletion()).Sum(d => d.GlobalPosition.X + d.GlobalPosition.Z):0}) items {_facility.Items.Count} events {_events.ExportEvents().Count} 173 {(Scp173 != null ? (Scp173.GlobalPosition / Units.BlitzToMeters).ToString("0.0") : "-")} 106 state {Scp106?.State:0} found {_facility.MapFound.Cast<bool>().Count(b => b)} npcs [{string.Join(",", NpcSaves.Save(this, _events).GroupBy(n => n.Type.Split('.').Last()).Select(g => $"{g.Key}:{g.Count()}/{g.Count(x => x.Owners.Count > 0)}owned"))}]";

    /// <summary>Keter (SAVEONQUIT + permadeath): dying deletes the save.</summary>
    void UpdatePermadeath()
    {
        // CB opens the menu once KillTimer < -360: the death menu
        if (_player.KillTimer < -360 && WorldState.SelectedEnding == "" && _pause is { Death: false } && !WantSpectate)   // co-op: watching the living first
        {
            _pause.DeathMsg = _player.DeathMsg;
            _pause.InfoDifficulty = ScpcbD.Core.Difficulty.Name(GameSettings.LaunchDifficulty);
            _pause.InfoSave = GameSettings.LaunchName;
            _pause.InfoSeed = LastSeed ?? "";
            _pause.CanLoad = () => !ScpcbD.Net.CoopNet.Active && HasOwnSave(out _);   // a co-op game isn't loaded alone
            _pause.LoadGame = LoadOwnSave;
            _pause.ShowDeath();
            if (ScpcbD.Net.CoopNet.Active) GD.Print("[net] death menu: nobody's left alive");
        }
        // co-op: the run is lost only once nobody's left alive (a dead player can be revived); a joiner has no save to lose
        bool runLost = _player.KillTimer < 0 && (!ScpcbD.Net.CoopNet.Active || (ScpcbD.Net.CoopNet.IsHost && LivingOthers().Count == 0));
        if (GameSettings.LaunchDifficulty == 3 && runLost && !_saveDeleted) { _saveDeleted = true; DeleteChaosSave(); }
        if (GameSettings.LaunchDifficulty == 2 && runLost && !_saveDeleted)
        {
            _saveDeleted = true;
            SaveData.Delete(GameSettings.LaunchName);
            if (ScpcbD.Net.CoopNet.Active) GD.Print($"[net] Keter: everyone's dead - the save \"{GameSettings.LaunchName}\" is deleted");
        }
    }

    /// <summary>Quitting from the pause menu: Keter saves here (and only here).</summary>
    public void OnQuit()
    {
        if (GameSettings.LaunchDifficulty == 2 && _player.KillTimer >= 0 && SaveBlocked() == null) SaveGame();
        // Chaos: quitting abandons the run - nothing is kept (user 2026-12-18: "quitting will erase the run")
        if (GameSettings.LaunchDifficulty == 3) DeleteChaosSave();
    }
}
