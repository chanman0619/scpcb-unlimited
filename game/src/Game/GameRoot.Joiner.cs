using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Net;
using ScpcbD.Player;
using ScpcbD.World;
namespace ScpcbD.Game;

/// <summary>
/// Network co-op, milestone 2 (2026-12-20, "continue with the joiners"): what a joined player gets of their own.
///   messages  - a message the host's game raises about them (Messages.ForOther) is shown on their screen;
///   vitals    - injuries, blood loss, infection, sanity, camera shake and light flicker, and what they wear, ~10 a
///               second; their death (with its message) both ways: the host's game kills them, or they die here
///               (a fall) and the host's copy of them dies too;
///   inventory - the host keeps it: their clicks (use, drop, move, combine, put away, keypad codes) go there as
///               commands, and the slots, the held item and their charge come back;
///   items     - every item in the world: shown/hidden (picked up), where it lies, new ones (914, drops) and gone ones;
///   sound     - the host's positional sounds near them (NPC voices and steps, doors, guns, SCPs), their own sounds
///               from the host's game, and NPCs' looping sounds (breath, drag, hum) started/stopped with their volume.
/// </summary>
public partial class GameRoot
{
    const byte EvMsg = 10, EvDied = 11, EvInv = 12, EvItem = 13, EvItemGone = 14, EvSound = 15, EvSound2D = 16, EvNpcAudio = 17, EvItemsEnd = 18, EvBatch = 19, EvAnnexUi = 20, EvLevers = 21, EvMoved = 23;
    const byte CmdAct = 1, CmdDied = 2, CmdUiPick = 3, CmdUiText = 4;

    // ---------------------------------------------------------------- host

    readonly Dictionary<int, (bool vis, Vector3 pos, float st, float st2)> _itemSent = new();
    readonly Dictionary<int, string> _invSent = new();
    readonly Dictionary<ushort, string> _audioSent = new();
    readonly HashSet<int> _deadSent = new();

    Remote? RemoteOf(PlayerController p) => _remotes.Values.FirstOrDefault(r => r.Pc == p);

    bool _netHooked;
    void HostHooks()
    {
        if (_netHooked) return;
        _netHooked = true;
        Messages.ForOther = (p, text, ticks) =>
        {
            if (RemoteOf(p) is not { } r) return;
            using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
            w.Write(EvMsg); w.Write(text); w.Write(ticks); w.Flush();
            CoopNet.I?.SendEvent(ms.ToArray(), r.Peer);
        };
        Sfx.Played3D = HostSound;
        Inventory.ReviveUse = ReviveWith;
        ScpcbD.Game.Events.EventSystem.IntroRespawn = IntroRespawn;
        ScpcbD.Game.Events.EventSystem.IntroAllIn = () => CoopNet.I is not { } n || _remotes.Values.Count(x => x.Pc != null) >= n.Members.Count - 1;
        ScpcbD.Annex.AnnexUi.Relay = RelayAnnexUi;
        PlayerController.Moved = (pc, yaw) =>
        {
            if (RemoteOf(pc) is not { } r) return;
            r.MovedTo = pc.GlobalPosition; r.MovedUntil = Time.GetTicksMsec() + 3000;
            using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
            w.Write(EvMoved); w.Write(pc.GlobalPosition.X); w.Write(pc.GlobalPosition.Y); w.Write(pc.GlobalPosition.Z); w.Write(yaw); w.Flush();
            CoopNet.I?.SendEvent(ms.ToArray(), r.Peer);
            if (CoopNet.Log) GD.Print($"[net] moved {CoopNet.I?.NameOf(r.Slot)} to {pc.GlobalPosition:0.0}");
        };
    }

    static void ClearNetHooks() { ScpcbD.Annex.AnnexUi.Relay = null; Messages.ForOther = null; Sfx.Played3D = null; KeypadUi.NetSubmit = null; Inventory.NetAct = null; Inventory.ReviveUse = null; PlayerController.Moved = null; ScpcbD.Game.Events.EventSystem.IntroRespawn = null; ScpcbD.Game.Events.EventSystem.IntroAllIn = null; }

    /// <summary>Sounds a player's own body makes on their machine already (steps, breathing): not sent to them.</summary>
    static bool OwnSound(string path) => path.Contains("Step", System.StringComparison.OrdinalIgnoreCase) || path.Contains("breath", System.StringComparison.OrdinalIgnoreCase)
        || path.Contains("\\Run", System.StringComparison.OrdinalIgnoreCase) || path.Contains("Gunshot", System.StringComparison.OrdinalIgnoreCase);

    void SendSound2D(int peer, string path, float vol)
    {
        using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
        w.Write(EvSound2D); w.Write(path); w.Write(vol); w.Flush();
        CoopNet.I?.SendEvent(ms.ToArray(), peer);
    }

    void HostSound(Node3D at, string path, float rangeBlitz, float vol)
    {
        if (_remotes.Count == 0 || !at.IsInsideTree()) return;
        var pos = at.GlobalPosition;
        float range = rangeBlitz * Units.BlitzToMeters + 2f;
        ushort npc = 0;
        for (Node? n = at; n != null && n != this; n = n.GetParent())
            if (n is Node3D n3 && _npcId.TryGetValue(n3, out var id)) { npc = id; break; }
        foreach (var r in _remotes.Values)
        {
            if (r.Pc is not { } pc || !IsInstanceValid(pc) || CoopNet.I?.Members.FirstOrDefault(m => m.Peer == r.Peer)?.InGame != true) continue;
            if (at == pc || pc.IsAncestorOf(at)) { if (!OwnSound(path)) SendSound2D(r.Peer, path, vol); continue; }   // their own body
            if ((r.Ears ?? pc.GlobalPosition).DistanceTo(pos) > range) continue;
            using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
            w.Write(EvSound); w.Write(path); w.Write(pos.X); w.Write(pos.Y); w.Write(pos.Z); w.Write(rangeBlitz); w.Write(vol); w.Write(npc); w.Flush();
            CoopNet.I?.SendEvent(ms.ToArray(), r.Peer);
        }
    }

    void HostJoinerTick()
    {
        // --nethurt (test): hurt every joined player at 25 s in, kill them at 40 s
        if (CmdArgs.All.Contains("--nethurt"))
            foreach (var r in _remotes.Values)
                if (r.Pc is { } hp && IsInstanceValid(hp) && hp.KillTimer >= 0)
                {
                    if (_frames == 70 * 25) { hp.Injuries += 2.5f; hp.CameraShake = 10; Players.FocusOn(hp); Messages.Show("Something cut you.", 70 * 4); Players.FocusOn(_player); GD.Print("[net] hurt test: injuries now " + hp.Injuries); }
                    if (_frames == 70 * 40) { hp.Kill("Subject D-9341 was killed in a test."); }
                }
        foreach (var r in _remotes.Values)
        {
            if (r.Pc is not { } pc || !IsInstanceValid(pc)) continue;
            if (CoopNet.I?.Members.FirstOrDefault(m => m.Peer == r.Peer)?.InGame != true) continue;
            // their death, once
            if (pc.KillTimer < 0 && _deadSent.Add(r.Peer))
            {
                using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
                w.Write(EvDied); w.Write(pc.DeathMsg ?? ""); w.Flush();
                CoopNet.I!.SendEvent(ms.ToArray(), r.Peer);
                GD.Print($"[net] {CoopNet.I.NameOf(r.Slot)} died: {pc.DeathMsg}");
            }
            // vitals, ~10 a second
            if (_frames % 7 == 0)
            {
                using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
                w.Write(pc.Injuries); w.Write(pc.Bloodloss); w.Write(pc.Infect); w.Write(pc.Sanity); w.Write(pc.CameraShake); w.Write(pc.LightBlink);
                w.Write((byte)pc.WearingGasMask); w.Write((byte)pc.WearingVest); w.Write((byte)pc.WearingHazmat); w.Write((byte)pc.WearingNightVision);
                w.Write((byte)pc.Wearing1499); w.Write((byte)pc.Wearing714);
                w.Flush();
                CoopNet.I!.SendPersonal(r.Peer, ms.ToArray());
            }
            // the inventory, when it changes
            if (_frames % 5 == 0 && pc.Inv is { } inv)
            {
                var slots = inv.Slots.Select(s => s == null ? "-" : $"{s.Data.Id}:{s.Data.State:0.#}:{s.Data.State2:0.#}" + (s.Data.InvSlots > 0 ? "[" + string.Join(";", s.Data.SecondInv.Take(s.Data.InvSlots).Select(c => c?.Id ?? -1)) + "]" : ""));
                string key = string.Join(",", slots) + "|" + System.Array.IndexOf(inv.Slots, inv.SelectedItem);
                if (!_invSent.TryGetValue(r.Peer, out var was) || was != key)
                {
                    _invSent[r.Peer] = key;
                    using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
                    w.Write(EvInv); w.Write((byte)inv.Slots.Length);
                    foreach (var s in inv.Slots)
                    {
                        w.Write(s?.Data.Id ?? -1);
                        if (s == null) continue;
                        w.Write(s.Data.State); w.Write(s.Data.State2); w.Write(s.Data.TempName); w.Write(s.Data.Name);
                        // a wallet's or clipboard's pockets
                        s.Data.EnsureSlots();
                        w.Write((byte)s.Data.InvSlots); w.Write(s.Data.UseInvImg2);
                        for (int k = 0; k < s.Data.InvSlots; k++)
                        {
                            var c = s.Data.SecondInv[k];
                            w.Write(c?.Id ?? -1);
                            if (c != null) { w.Write(c.TempName); w.Write(c.Name); w.Write(c.State); }
                        }
                    }
                    w.Write((sbyte)System.Array.IndexOf(inv.Slots, inv.SelectedItem));
                    w.Flush();
                    CoopNet.I!.SendEvent(ms.ToArray(), r.Peer);
                    if (CoopNet.Log) GD.Print($"[net] {System.DateTime.Now:HH:mm:ss.fff} {CoopNet.I.NameOf(r.Slot)}'s inventory: [{string.Join(", ", inv.Slots.Where(s => s != null).Select(s => s!.Data.TempName))}] holding {inv.SelectedItem?.Data.TempName ?? "-"}");
                }
            }
        }
        if (_frames % 10 == 5) ItemChanges(0);
        if (_frames % 5 == 2) LeverChanges(0);
        BoxTestHost();
        // --netpictest (test): at 30 s the host's view, as a picture with no file, shown on the first joiner's screen
        if (CmdArgs.All.Contains("--netpictest") && _frames == 70 * 30 && _remotes.Values.FirstOrDefault(r => r.Pc != null)?.Pc is { } pp && ScpcbD.Annex.Annex.Current?.Ui is { } pui)
        {
            var shot = ImageTexture.CreateFromImage(GetViewport().GetTexture().GetImage());
            Players.FocusOn(pp); pui.ShowPicture(shot, "A test photo from the host."); Players.FocusOn(_player);
            GD.Print($"[net] pictest: sent a {shot.GetWidth()}x{shot.GetHeight()} picture with no file");
        }
        // --netlevertest (test): every lever on at 30 s
        if (CmdArgs.All.Contains("--netlevertest") && _frames == 70 * 30)
        {
            foreach (var l in _facility.Levers) if (IsInstanceValid(l)) { l.Pitch = 80; l.Refresh(); }
            GD.Print($"[net] levertest: all {_facility.Levers.Count} levers on; tram line linked {ScpcbD.World.TramNetwork.Linked}");
        }
        if (_frames % 10 == 0) NpcAudioChanges();
    }

    /// <summary>The world's items that changed since last time (or all of them, for a player just in).</summary>
    void ItemChanges(int peer)
    {
        var seen = new HashSet<int>();
        var batch = new List<byte[]>();
        foreach (var it in _facility.Items)
        {
            if (!IsInstanceValid(it) || it.IsQueuedForDeletion()) continue;
            int id = it.Data.Id;
            seen.Add(id);
            var now = (it.Visible, it.GlobalPosition, it.Data.State, it.Data.State2);
            if (peer == 0 && _itemSent.TryGetValue(id, out var was) && was.vis == now.Visible && was.pos.DistanceTo(now.GlobalPosition) < 0.02f && was.st == now.State && was.st2 == now.State2) continue;
            if (peer == 0) _itemSent[id] = now;
            using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
            w.Write(EvItem); w.Write(id); w.Write(it.Data.TempName); w.Write(it.Data.Name); w.Write(it.Visible);
            var g = it.GlobalPosition; w.Write(g.X); w.Write(g.Y); w.Write(g.Z); w.Write(it.Rotation.Y); w.Write(it.Data.State); w.Write(it.Data.State2);
            w.Flush();
            batch.Add(ms.ToArray());
        }
        if (peer == 0)
            foreach (var gone in _itemSent.Keys.Where(k => !seen.Contains(k)).ToList())
            {
                _itemSent.Remove(gone);
                batch.Add(new[] { EvItemGone, (byte)(gone & 255), (byte)((gone >> 8) & 255), (byte)((gone >> 16) & 255), (byte)(gone >> 24) });
            }
        if (peer != 0) batch.Add(new[] { EvItemsEnd });   // that was all of them: theirs that aren't ours can go
        SendBatch(batch, peer);
        if (CoopNet.Log && batch.Count > 0 && (peer != 0 || batch.Count < 400)) GD.Print($"[net] items: {batch.Count} changes sent{(peer != 0 ? " (everything, to a player just in)" : "")}");
    }

    // ---------------------------------------------------------------- levers (tram power and line, remote doors, ...)

    int[] _leverSent = System.Array.Empty<int>();

    /// <summary>Levers that moved (or all of them, for a player just in): index, pitch, locked.</summary>
    void LeverChanges(int peer)
    {
        var lv = _facility.Levers;
        if (peer == 0 && _leverSent.Length != lv.Count) { _leverSent = lv.Select(Code).ToArray(); return; }
        using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
        w.Write(EvLevers); w.Write(lv.Count);
        int n = 0;
        var body = new List<(int i, LeverNode l)>();
        for (int i = 0; i < lv.Count; i++)
        {
            if (!IsInstanceValid(lv[i])) continue;
            int c = Code(lv[i]);
            if (peer == 0 && _leverSent[i] == c) continue;
            if (peer == 0) _leverSent[i] = c;
            body.Add((i, lv[i]));
        }
        if (body.Count == 0) return;
        w.Write(body.Count);
        foreach (var (i, l) in body) { w.Write(i); w.Write(l.Pitch); w.Write(l.Locked); n++; }
        w.Flush();
        CoopNet.I!.SendEvent(ms.ToArray(), peer);
        if (CoopNet.Log && (peer != 0 || n < 10)) GD.Print($"[net] levers: {n} sent{(peer != 0 ? " (all)" : "")}");
        static int Code(LeverNode l) => GodotObject.IsInstanceValid(l) ? (int)Mathf.Round(l.Pitch) * 2 + (l.Locked ? 1 : 0) : 0;
    }

    void ApplyLevers(BinaryReader r)
    {
        int count = r.ReadInt32(), n = r.ReadInt32();
        var lv = _facility.Levers;
        if (count != lv.Count && !_leverWarned) { _leverWarned = true; GD.PrintErr($"[net] the host has {count} levers, this game {lv.Count}: they may not line up"); }
        for (int k = 0; k < n; k++)
        {
            int i = r.ReadInt32(); float pitch = r.ReadSingle(); bool locked = r.ReadBoolean();
            if (i >= lv.Count || !IsInstanceValid(lv[i])) continue;
            lv[i].Pitch = pitch; lv[i].Locked = locked; lv[i].Refresh();
        }
        if (CoopNet.Log && n > 0) GD.Print($"[net] levers: {n} from the host");
    }
    bool _leverWarned;

    /// <summary>Many events as one message (the full item list was ~1,100 messages, which held up what came after).</summary>
    void SendBatch(List<byte[]> batch, int peer)
    {
        for (int at = 0; at < batch.Count; at += 500)
        {
            using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
            var part = batch.Skip(at).Take(500).ToList();
            w.Write(EvBatch); w.Write(part.Count);
            foreach (var b in part) { w.Write(b.Length); w.Write(b); }
            w.Flush();
            CoopNet.I!.SendEvent(ms.ToArray(), peer);
        }
    }

    /// <summary>An NPC's looping sounds (the players set to loop), in the order it made them.</summary>
    static List<AudioStreamPlayer3D> Loops(Node n)
    {
        var list = new List<AudioStreamPlayer3D>();
        void Walk(Node x) { foreach (var c in x.GetChildren()) { if (c is AudioStreamPlayer3D a && Looping(a.Stream)) list.Add(a); if (c is not AudioStreamPlayer3D) Walk(c); } }
        Walk(n);
        return list;
    }
    static bool Looping(AudioStream? s) => s is AudioStreamOggVorbis { Loop: true } || s is AudioStreamWav { LoopMode: not AudioStreamWav.LoopModeEnum.Disabled };

    void NpcAudioChanges()
    {
        foreach (var (n, id) in _npcId)
        {
            if (!IsInstanceValid(n)) continue;
            var loops = Loops(n);
            if (loops.Count == 0) continue;
            string key = string.Join(",", loops.Select(a => a.Playing ? ((int)a.VolumeDb).ToString() : "x"));
            if (_audioSent.TryGetValue(id, out var was) && was == key) continue;
            _audioSent[id] = key;
            using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
            w.Write(EvNpcAudio); w.Write(id); w.Write((byte)loops.Count);
            foreach (var a in loops) { w.Write(a.Playing); w.Write(a.VolumeDb); }
            w.Flush();
            CoopNet.I!.SendEvent(ms.ToArray());
        }
    }

    // ---------------------------------------------------------------- the annex's screens (AnnexUi), relayed

    readonly Dictionary<int, System.Delegate> _uiAnswer = new();   // peer -> the open dialog's / prompt's callback

    /// <summary>Screens the annex asks for every frame while they last (they fade when it stops): sent a few times a
    /// second, and kept up on the joined player's machine between.</summary>
    static readonly HashSet<string> Continuous = new() { "Progress", "Tint", "Vines", "Vignette", "NpcMeter", "RemoteScreen", "BigText" };
    readonly Dictionary<string, (ulong frame, string sig)> _uiSent = new();

    void RelayAnnexUi(PlayerController p, string what, object?[] args)
    {
        if (RemoteOf(p) is not { } r) return;
        if (Continuous.Contains(what))
        {
            string key = $"{r.Peer}:{what}:{(what == "NpcMeter" ? args[0] : "")}";
            string sig = string.Join("|", args.Select(a => a is float f ? f.ToString("0.00") : a?.ToString() ?? ""));
            ulong now = Engine.GetPhysicsFrames();
            if (_uiSent.TryGetValue(key, out var last) && (now - last.frame < 3 || (last.sig == sig && now - last.frame < 10))) return;
            _uiSent[key] = (now, sig);
        }
        using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
        w.Write(EvAnnexUi); w.Write(what); w.Write((byte)args.Length);
        foreach (var a in args)
            switch (a)
            {
                case string s: w.Write('s'); w.Write(s); break;
                case float f: w.Write('f'); w.Write(f); break;
                case int i: w.Write('i'); w.Write(i); break;
                case Color c: w.Write('c'); w.Write(c.R); w.Write(c.G); w.Write(c.B); w.Write(c.A); break;
                case byte[] bytes: w.Write('b'); w.Write(bytes.Length); w.Write(bytes); break;
                case string[] arr: w.Write('a'); w.Write(arr.Length); foreach (var x in arr) w.Write(x); break;
                case System.Delegate d: w.Write('d'); _uiAnswer[r.Peer] = d; break;   // answered from their machine
                default: w.Write('n'); break;
            }
        w.Flush();
        CoopNet.I?.SendEvent(ms.ToArray(), r.Peer);
        if (CoopNet.Log && !Continuous.Contains(what)) GD.Print($"[net] annex screen for {CoopNet.I?.NameOf(r.Slot)}: {what}");
    }

    void AnswerUi(Remote r, object answer)
    {
        if (!_uiAnswer.Remove(r.Peer, out var d) || r.Pc is not { } pc) return;
        Players.FocusOn(pc);   // the callback acts for them
        try { d.DynamicInvoke(answer); }
        catch (System.Exception ex) { GD.PushError("annex answer: " + (ex.InnerException ?? ex).Message); }
        finally { Players.FocusOn(_player); }
    }

    void ShowAnnexUi(BinaryReader r)
    {
        string what = r.ReadString(); int n = r.ReadByte();
        var args = new object?[n];
        for (int i = 0; i < n; i++)
            switch (r.ReadChar())
            {
                case 's': args[i] = r.ReadString(); break;
                case 'f': args[i] = r.ReadSingle(); break;
                case 'i': args[i] = r.ReadInt32(); break;
                case 'c': args[i] = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); break;
                case 'b': { int k = r.ReadInt32(); args[i] = r.ReadBytes(k); break; }
                case 'a': { int k = r.ReadInt32(); var arr = new string[k]; for (int j = 0; j < k; j++) arr[j] = r.ReadString(); args[i] = arr; break; }
                case 'd':
                    args[i] = what == "Prompt"
                        ? new System.Action<string>(t => SendAnswer(CmdUiText, w => w.Write(t)))
                        : new System.Action<int>(k => SendAnswer(CmdUiPick, w => w.Write(k)));
                    break;
                default: args[i] = null; break;
            }
        if (ScpcbD.Annex.Annex.Current?.Ui is not { } ui) return;
        if (what == "ShowBinder")   // the storage clipboard: its filed items by id
        {
            var filed = ((string[]?)args[0] ?? System.Array.Empty<string>()).Select(x => int.TryParse(x, out int id) ? ItemById(id)?.Data : null).Where(d => d != null).Select(d => d!).ToList();
            ScpcbD.Player.DocCollection.Update(_inventory, _facility.Items);
            ui.ShowBinder(filed);
            if (CoopNet.Log) GD.Print($"[net] annex screen: ShowBinder ({filed.Count} items)");
            return;
        }
        if (what == "ShowPicture")   // a picture by its resource path, when it has one; else its caption on a page
        {
            string path = args[0] as string ?? "";
            var tex = path != "" && ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
            // a picture made in the host's game (SCP-105's photos): sent as a JPEG
            if (tex == null && args.Length > 2 && args[2] is byte[] { Length: > 0 } jpg)
            {
                var img = new Image();
                if (img.LoadJpgFromBuffer(jpg) == Error.Ok) tex = ImageTexture.CreateFromImage(img);
                if (CoopNet.Log) GD.Print($"[net] annex picture: {jpg.Length / 1024} KB, {img.GetWidth()}x{img.GetHeight()}");
                if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netshot-pic=")) is { } ps) GetTree().CreateTimer(1.0).Timeout += () => GetViewport().GetTexture().GetImage().SavePng(ps[14..]);
            }
            if (tex != null) ui.ShowPicture(tex, (string)args[1]!); else ui.ShowDocument("", (string)args[1]!);
            return;
        }
        var m = typeof(ScpcbD.Annex.AnnexUi).GetMethod(what);
        if (m == null || m.GetParameters().Length != n) return;
        try { m.Invoke(ui, args); }
        catch (System.Exception ex) { GD.PushError($"annex screen {what}: {(ex.InnerException ?? ex).Message}"); }
        if (Continuous.Contains(what)) _uiKeep[$"{what}:{(what == "NpcMeter" ? args[0] : "")}"] = (m, args, Time.GetTicksMsec() + 350);
        else if (CoopNet.Log) GD.Print($"[net] annex screen: {what}");
    }

    readonly Dictionary<string, (System.Reflection.MethodInfo m, object?[] args, ulong until)> _uiKeep = new();

    /// <summary>Joined player: the annex's every-frame screens kept up between the host's updates.</summary>
    void KeepAnnexUi()
    {
        if (_uiKeep.Count == 0 || ScpcbD.Annex.Annex.Current?.Ui is not { } ui) return;
        ulong now = Time.GetTicksMsec();
        foreach (var (k, v) in _uiKeep.ToList())
        {
            if (now > v.until) { _uiKeep.Remove(k); continue; }
            try { v.m.Invoke(ui, v.args); } catch (System.Exception) { _uiKeep.Remove(k); }
        }
    }

    void SendAnswer(byte kind, System.Action<BinaryWriter> body)
    {
        using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
        w.Write(kind); body(w); w.Flush();
        CoopNet.I?.SendCommand(ms.ToArray());
    }

    /// <summary>A joined player's command: an inventory action, or their death on their machine.</summary>
    public void NetCommand(int peer, byte[] b)
    {
        if (!_remotes.TryGetValue(peer, out var r) || r.Pc is not { } pc || b.Length == 0) return;
        using var rd = new BinaryReader(new MemoryStream(b));
        switch (rd.ReadByte())
        {
            case CmdAct:
            {
                var act = new PlayerAct((PlayerActKind)rd.ReadByte(), rd.ReadSByte(), rd.ReadSByte(), rd.ReadString(), rd.ReadSByte());
                pc.Acts.Enqueue(act);
                if (CoopNet.Log) GD.Print($"[net] {CoopNet.I?.NameOf(r.Slot)}: {act.Kind} slot {act.Slot}{(act.Slot2 >= 0 ? " -> " + act.Slot2 : "")}{(act.Code != "" ? " code " + act.Code : "")}");
                break;
            }
            case CmdUiPick: AnswerUi(r, rd.ReadInt32()); break;
            case CmdUiText: AnswerUi(r, rd.ReadString()); break;
            case CmdDied:
            {
                string msg = rd.ReadString();
                if (pc.KillTimer >= 0) { _deadSent.Add(peer); pc.Kill(msg); GD.Print($"[net] {CoopNet.I?.NameOf(r.Slot)} died on their side: {msg}"); }
                break;
            }
        }
    }

    // ---------------------------------------------------------------- client

    Dictionary<int, ItemNode>? _itemsById;
    bool _myDeathFromHost, _myDeathSent;

    void ClientHooks()
    {
        if (_netHooked) return;
        _netHooked = true;
        Inventory.NetAct = a =>
        {
            using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
            w.Write(CmdAct); w.Write((byte)a.Kind); w.Write((sbyte)a.Slot); w.Write((sbyte)a.Slot2); w.Write(a.Code ?? ""); w.Write((sbyte)a.Slot3); w.Flush();
            CoopNet.I?.SendCommand(ms.ToArray());
            if (CoopNet.Log) GD.Print($"[net] sent {a.Kind} slot {a.Slot}{(a.Slot2 >= 0 ? " -> " + a.Slot2 : "")}");
        };
        KeypadUi.NetSubmit = (door, code) => { Inventory.NetAct?.Invoke(new PlayerAct(PlayerActKind.Code, Code: code)); return true; };
    }

    ItemNode? _ntItem;
    void ClientJoinerTick()
    {
        KeepAnnexUi();
        // --netsoundtest: stand beside an NPC (173 if it's about, else a person) and count what's heard
        if (CmdArgs.All.Contains("--netsoundtest") && _frames == 600)
        {
            var near = _puppets.Values.Where(n => IsInstanceValid(n) && n.Visible).OrderBy(n => n is ScpcbD.World.Npcs.Npc173 ? 0 : 1).ThenBy(n => n.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
            if (near != null) { _player.Teleport(near.GlobalPosition + near.GlobalBasis.Z * 1.5f + Vector3.Up * 0.2f, 0); GD.Print($"[net] soundtest: beside {near.Name} ({near.GetType().Name}) at {near.GlobalPosition:0.0}; sounds so far {_soundsGot}"); }
        }
        if (CmdArgs.All.Contains("--netsoundtest") && _frames == 1300) GD.Print($"[net] soundtest: sounds after 10 s beside it: {_soundsGot}, npc loop updates {_loopUpdates}, playing loops on puppets {_puppets.Values.Where(IsInstanceValid).Sum(p => Loops(p).Count(a => a.Playing))}");
        if (CmdArgs.All.Contains("--netlevertest") && _frames % 350 == 0) GD.Print($"[net] levers on here: {_facility.Levers.Count(l => IsInstanceValid(l) && l.On)}/{_facility.Levers.Count}; tram line linked {ScpcbD.World.TramNetwork.Linked}");
        if (CoopNet.Log && _frames % 350 == 0) GD.Print($"[net] me: slots [{string.Join(",", _inventory.Slots.Where(s => s != null).Select(s => s!.Data.TempName))}] injuries {_player.Injuries:0.00} blood {_player.Bloodloss:0.0} dead {_player.KillTimer < 0} | items synced {_itemsSynced} made {_itemsMade} | sounds {_soundsGot}");
        // --netinvtest: go to the nearest item lying about, pick it up (through the host), hold it, drop it
        if (CmdArgs.All.Contains("--netinvtest"))
        {
            if (_frames == 600)
            {
                // one on the floor of this storey, so standing beside it is standing on that floor
                float feet = _player.GlobalPosition.Y;
                _ntItem = _facility.Items.Where(i => IsInstanceValid(i) && i.Visible && !i.Data.Picked && i.Data.TempName is not ("1123" or "veryfinevest")
                        && Mathf.Abs(i.GlobalPosition.Y - feet) < 0.4f)
                    .OrderBy(i => i.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
                if (_ntItem != null)
                {
                    var at = _ntItem.GlobalPosition;
                    _player.Teleport(new Vector3(at.X + 0.7f, feet + 0.05f, at.Z), 0);
                    GD.Print($"[net] invtest: going for {_ntItem.Data.TempName} #{_ntItem.Data.Id} at {at:0.00}");
                }
            }
            if (_ntItem != null && _frames is > 600 and < 720)
            {
                _player.Crouch = true;   // down to it
                var d = _ntItem.GlobalPosition - _player.Camera.GlobalPosition;
                _player.YawDeg = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)); _player.PitchDeg = -Mathf.RadToDeg(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()));
                if (_frames == 700) _sendButtons |= 3;
            }
            if (_frames == 720) _player.Crouch = false;
            if (_frames == 699) GD.Print($"[net] invtest: standing at {_player.GlobalPosition:0.00} cam {_player.Camera.GlobalPosition:0.00} pitch {_player.Camera.Rotation.X:0.00}, item at {_ntItem?.GlobalPosition:0.00}; in reach here: {_inventory.ClosestItem?.Data.Id.ToString() ?? "none"}");
            if (_frames == 850) GD.Print($"[net] invtest: my slots [{string.Join(", ", _inventory.Slots.Where(s => s != null).Select(s => s!.Data.TempName + "#" + s.Data.Id))}], item visible here {_ntItem?.Visible}");
            if (_frames == 860 && _ntItem != null && System.Array.IndexOf(_inventory.Slots, _ntItem) is var u && u >= 0) Inventory.NetAct?.Invoke(new PlayerAct(PlayerActKind.Use, u));
            if (_frames == 885)
            {
                GD.Print($"[net] invtest: after use: holding {_inventory.SelectedItem?.Data.TempName ?? "-"}");
                if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netshot=")) is { } shot) GetViewport().GetTexture().GetImage().SavePng(shot[10..]);
            }
            if (_frames == 900 && _ntItem != null && System.Array.IndexOf(_inventory.Slots, _ntItem) is var k && k >= 0) Inventory.NetAct?.Invoke(new PlayerAct(PlayerActKind.Drop, k));
            if (_frames == 1050) GD.Print($"[net] invtest: after the drop: slots [{string.Join(", ", _inventory.Slots.Where(s => s != null).Select(s => s!.Data.TempName))}], item visible {_ntItem?.Visible} at {_ntItem?.GlobalPosition:0.00}");
        }
        BoxTestClient();
        // my death here (a fall...): the host's copy of me dies too
        if (_player.KillTimer < 0 && !_myDeathFromHost && !_myDeathSent)
        {
            _myDeathSent = true;
            using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
            w.Write(CmdDied); w.Write(_player.DeathMsg ?? ""); w.Flush();
            CoopNet.I?.SendCommand(ms.ToArray());
        }
    }

    // ---------------------------------------------------------------- --netboxtest

    void BoxTestHost()
    {
        if (!CmdArgs.All.Contains("--netboxtest") || _frames != 70 * 30) return;
        var bob = _remotes.Values.FirstOrDefault(r => r.Pc?.Inv != null)?.Pc;
        if (bob?.Inv is not { } bi) return;
        ItemNode Give(string n, string t) { var it = _facility.SpawnItem(n, t, 0, 0, 0); it.GlobalPosition = bob.GlobalPosition; bi.PickItem(it); return it; }
        Players.FocusOn(bob);
        var wallet = Give("Wallet", "wallet");
        var key = Give("Level 1 Key Card", "key1"); var coin = Give("Quarter", "25ct");
        bi.SelectedItem = key; bi.Combine(key, wallet); bi.SelectedItem = coin; bi.Combine(coin, wallet); bi.SelectedItem = null;
        var clip = Give(ScpcbD.Player.StorageClip.Name, ScpcbD.Player.StorageClip.Temp);
        var paper = Give("Document SCP-173", "paper");
        bi.SelectedItem = paper; bi.Combine(paper, clip); bi.SelectedItem = null;
        Players.FocusOn(_player);
        GD.Print($"[net] boxtest: Bob [{string.Join(",", bi.Slots.Where(s => s != null).Select(s => s!.Data.TempName))}], wallet holds [{string.Join(",", Inventory.Contents(wallet.Data).Select(c => c.TempName))}], clip holds [{string.Join(",", Inventory.Contents(clip.Data).Select(c => c.TempName))}]");
    }

    void BoxTestClient()
    {
        if (!CmdArgs.All.Contains("--netboxtest")) return;
        var inv = _inventory;
        var wallet = inv.Slots.FirstOrDefault(s => s?.Data.TempName == "wallet");
        string Pockets(ItemNode w) { w.Data.EnsureSlots(); return string.Join(",", Enumerable.Range(0, w.Data.InvSlots).Select(k => w.Data.SecondInv[k]?.TempName ?? "-")); }
        int ws = wallet == null ? -1 : System.Array.IndexOf(inv.Slots, wallet);
        void Act(PlayerActKind k, int a = -1, int b = -1) => Inventory.NetAct?.Invoke(new PlayerAct(k, ws, a, Slot3: b));
        switch (_frames)
        {
            case 70 * 40:
                GD.Print($"[net] boxtest: my wallet {(wallet != null ? "[" + Pockets(wallet) + "]" : "missing")}");
                if (wallet == null) return;
                inv.OpenContainer(wallet);   // as a double-click does
                GD.Print($"[net] boxtest: opened here: [{string.Join(",", inv.OtherSlots.Select(s => s?.Data.TempName ?? "-"))}]");
                int from = System.Array.FindIndex(inv.OtherSlots, s => s?.Data.TempName == "25ct");
                Act(PlayerActKind.BoxMove, from, 7);
                break;
            case 70 * 42: if (wallet != null) GD.Print($"[net] boxtest: after moving the quarter to pocket 7: [{Pockets(wallet)}] on screen [{string.Join(",", inv.OtherSlots.Select(s => s?.Data.TempName ?? "-"))}]"); Act(PlayerActKind.BoxSort); break;
            case 70 * 44: if (wallet != null) GD.Print($"[net] boxtest: after SORT: [{Pockets(wallet)}]"); Act(PlayerActKind.BoxDrop, System.Array.FindIndex(wallet?.Data.SecondInv ?? System.Array.Empty<ScpcbD.Sim.Items.ItemInstance?>(), d => d?.TempName == "key1")); break;
            case 70 * 46:
                if (wallet != null) GD.Print($"[net] boxtest: after taking the keycard out: [{Pockets(wallet)}]; keycard on the floor here: {_facility.Items.Any(i => IsInstanceValid(i) && i.Data.TempName == "key1" && i.Visible)}");
                inv.CloseContainer(); inv.ToggleInventory();
                int clip = System.Array.FindIndex(inv.Slots, s => s?.Data.TempName == ScpcbD.Player.StorageClip.Temp);
                Inventory.NetAct?.Invoke(new PlayerAct(PlayerActKind.Use, clip));
                break;
        }
    }

    ItemNode? ItemById(int id)
    {
        if (_itemsById == null || !_itemsById.TryGetValue(id, out var n) || !IsInstanceValid(n))
        {
            _itemsById = new();
            foreach (var it in _facility.Items) if (IsInstanceValid(it)) _itemsById[it.Data.Id] = it;
            _itemsById.TryGetValue(id, out n);
        }
        return n != null && IsInstanceValid(n) ? n : null;
    }

    ItemNode MakeItem(int id, string temp, string name, Vector3 at)
    {
        var b = at / Units.BlitzToMeters;
        var n = _facility.SpawnItem(name, temp, b.X, b.Y, -b.Z);
        n.Data.Id = id;
        _itemsById ??= new();
        _itemsById[id] = n;
        return n;
    }

    public void NetPersonal(byte[] b)
    {
        if (_player == null || !IsInstanceValid(_player) || _player.KillTimer < 0) return;
        using var r = new BinaryReader(new MemoryStream(b));
        _player.Injuries = r.ReadSingle(); _player.Bloodloss = r.ReadSingle(); _player.Infect = r.ReadSingle(); _player.Sanity = r.ReadSingle();
        _player.CameraShake = Mathf.Max(_player.CameraShake, r.ReadSingle()); _player.LightBlink = Mathf.Max(_player.LightBlink, r.ReadSingle());
        _player.WearingGasMask = r.ReadByte(); _player.WearingVest = r.ReadByte(); _player.WearingHazmat = r.ReadByte(); _player.WearingNightVision = r.ReadByte();
        _player.Wearing1499 = r.ReadByte(); _player.Wearing714 = r.ReadByte();
    }

    /// <summary>The joiner's half of the events above (from NetEvent).</summary>
    bool JoinerEvent(byte[] e)
    {
        using var r = new BinaryReader(new MemoryStream(e, 1, e.Length - 1));
        switch (e[0])
        {
            case EvBatch:
            {
                int n = r.ReadInt32();
                for (int i = 0; i < n; i++) NetEvent(r.ReadBytes(r.ReadInt32()));
                return true;
            }
            case EvAnnexUi:
                ShowAnnexUi(r);
                return true;
            case EvLevers:
                ApplyLevers(r);
                return true;
            case EvMoved:   // the host's game moved me (an elevator, the tram, the pocket dimension)
            {
                var at = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); float yaw = r.ReadSingle();
                _player.GlobalPosition = at; _player.Velocity = Vector3.Zero; _player.DropSpeed = 0;
                _player.YawDeg = Mathf.RadToDeg(yaw);
                _facility.UpdatePlayerRoom(_player.GlobalPosition);
                var hit = _player.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at, at + Vector3.Down * 3f, 1));
                GD.Print($"[net] the host moved me to {at:0.0} (floor below: {(hit.Count > 0 ? ((Vector3)hit["position"]).Y.ToString("0.00") + " " + ((Node)hit["collider"]).Name : "NONE")})");
                return true;
            }
            case EvRevived:
                RevivedByHost(r);
                return true;
            case EvMsg:
            {
                string text = r.ReadString(); float ticks = r.ReadSingle();
                Messages.Show(text, ticks);
                return true;
            }
            case EvDied:
            {
                string msg = r.ReadString();
                if (_player.KillTimer >= 0) { _myDeathFromHost = true; _player.Kill(msg); }
                GD.Print($"[net] I died: {msg}");
                return true;
            }
            case EvInv:
            {
                int n = r.ReadByte();
                var inv = _inventory;
                for (int i = 0; i < n; i++)
                {
                    int id = r.ReadInt32();
                    if (id < 0) { if (i < inv.Slots.Length) inv.Slots[i] = null; continue; }
                    float st = r.ReadSingle(), st2 = r.ReadSingle(); string temp = r.ReadString(), name = r.ReadString();
                    var it = ItemById(id) ?? MakeItem(id, temp, name, _player.GlobalPosition);
                    it.Data.State = st; it.Data.State2 = st2; it.Data.Picked = true; it.Visible = false;
                    if (i < inv.Slots.Length) inv.Slots[i] = it;
                    int pockets = r.ReadByte(); it.Data.UseInvImg2 = r.ReadBoolean();
                    if (pockets > 0) { it.Data.InvSlots = pockets; it.Data.EnsureSlots(); }
                    for (int k = 0; k < pockets; k++)
                    {
                        int cid = r.ReadInt32();
                        if (cid < 0) { it.Data.SecondInv[k] = null; continue; }
                        string ct = r.ReadString(), cn = r.ReadString(); float cs = r.ReadSingle();
                        var cnode = ItemById(cid) ?? MakeItem(cid, ct, cn, _player.GlobalPosition);
                        cnode.Data.State = cs; cnode.Data.Picked = true; cnode.Visible = false;
                        it.Data.SecondInv[k] = cnode.Data;
                        inv.Remember(cnode);
                    }
                }
                inv.RefreshOther();
                int sel = r.ReadSByte();
                if (!inv.InvOpen) inv.SelectedItem = sel >= 0 && sel < inv.Slots.Length ? inv.Slots[sel] : null;
                if (CoopNet.Log) GD.Print($"[net] {System.DateTime.Now:HH:mm:ss.fff} f={_frames} my inventory: [{string.Join(", ", inv.Slots.Where(s => s != null).Select(s => s!.Data.TempName))}] holding {inv.SelectedItem?.Data.TempName ?? "-"}");
                return true;
            }
            case EvItem:
            {
                int id = r.ReadInt32(); string temp = r.ReadString(), name = r.ReadString(); bool vis = r.ReadBoolean();
                var pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); float yaw = r.ReadSingle(), st = r.ReadSingle(), st2 = r.ReadSingle();
                _hostItems.Add(id);
                var it = ItemById(id);
                if (it == null) { it = MakeItem(id, temp, name, pos); _itemsMade++; }
                if (System.Array.IndexOf(_inventory.Slots, it) >= 0 && vis == false) { it.Data.State = st; it.Data.State2 = st2; return true; }   // mine: the inventory event says
                it.Visible = vis; it.Data.Picked = !vis;
                if (it.GlobalPosition.DistanceTo(pos) > 0.02f) { it.GlobalPosition = pos; it.Rotation = it.Rotation with { Y = yaw }; it.Wake(); }
                it.Data.State = st; it.Data.State2 = st2;
                _itemsSynced++;
                return true;
            }
            case EvItemsEnd:
            {
                // the host's items have all been named: ours that it hasn't (an id it doesn't have) aren't in its game
                var orphans = _facility.Items.Where(i => IsInstanceValid(i) && !_hostItems.Contains(i.Data.Id) && System.Array.IndexOf(_inventory.Slots, i) < 0).ToList();
                foreach (var o in orphans) { _facility.RemoveItem(o); _itemsById?.Remove(o.Data.Id); }
                GD.Print($"[net] items: {_hostItems.Count} from the host ({_itemsMade} made here), {orphans.Count} of ours it doesn't have removed");
                return true;
            }
            case EvItemGone:
            {
                int id = e[1] | (e[2] << 8) | (e[3] << 16) | (e[4] << 24);
                if (ItemById(id) is { } it) { for (int i = 0; i < _inventory.Slots.Length; i++) if (_inventory.Slots[i] == it) _inventory.Slots[i] = null; _facility.RemoveItem(it); _itemsById?.Remove(id); }
                return true;
            }
            case EvSound:
            case EvSound2D:
            {
                string path = r.ReadString();
                if (e[0] == EvSound2D) { Sfx.Play2D(this, path, r.ReadSingle()); return true; }
                var pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); float range = r.ReadSingle(), vol = r.ReadSingle(); ushort npc = r.ReadUInt16();
                // on its puppet (a puppet doesn't process: the sound has to, or it stays silent)
                if (npc != 0 && _puppets.TryGetValue(npc, out var pn) && IsInstanceValid(pn)) { if (Sfx.Play3D(pn, path, range, vol) is { } ps) ps.ProcessMode = ProcessModeEnum.Always; _soundsGot++; return true; }
                var at = new Node3D { Name = "NetSound" };
                AddChild(at);
                at.GlobalPosition = pos;
                var p = Sfx.Play3D(at, path, range, vol);
                if (p != null) p.Finished += at.QueueFree; else at.QueueFree();
                _soundsGot++;
                return true;
            }
            case EvNpcAudio:
            {
                ushort id = r.ReadUInt16(); int n = r.ReadByte();
                _loopUpdates++;
                if (!_puppets.TryGetValue(id, out var pn) || !IsInstanceValid(pn)) return true;
                var loops = Loops(pn);
                for (int i = 0; i < n; i++)
                {
                    bool on = r.ReadBoolean(); float db = r.ReadSingle();
                    if (i >= loops.Count) continue;
                    var a = loops[i];
                    a.VolumeDb = db;
                    a.ProcessMode = ProcessModeEnum.Always;
                    if (on && !a.Playing) a.Play(); else if (!on && a.Playing) a.Stop();
                }
                return true;
            }
        }
        return false;
    }
    int _itemsMade, _itemsSynced, _soundsGot, _loopUpdates;
    readonly HashSet<int> _hostItems = new();
}
