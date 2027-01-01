using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Godot;
using ScpcbD.Core;
using ScpcbD.Net;
using ScpcbD.Player;
using ScpcbD.World;
namespace ScpcbD.Game;

/// <summary>
/// The game side of network co-op (see <see cref="CoopNet"/>). Milestone 1 (2026-12-20):
///   host   - sends a joining player the game as a save, gives them a body here (a remote PlayerController driven by
///            what they send), and streams every player, every NPC (position, facing, animation frame, shown) and the
///            doors to them;
///   client - loads that save, freezes its own NPCs into puppets the host's stream moves (any the host doesn't have
///            go), runs no events or annex SCPs of its own, and sends its body and buttons: the host does the rest
///            (doors, items, click spots happen there, through the remote player's own Interaction).
/// Not yet: inventories, health/death and messages back to the client, annex SCPs' own bodies, NPC sounds.
/// </summary>
public partial class GameRoot : INetGame
{
    // ---------------------------------------------------------------- shared

    const byte EvAnnounce = 1, EvDespawn = 2, EvDoorsAll = 3, EvDoor = 4, EvAnnounceEnd = 5;
    int _netSent;
    static readonly Dictionary<System.Type, (FieldInfo? frame, MethodInfo? set)> _frameOf = new();

    /// <summary>An NPC's model node (its _obj): where it sits in the body, its turn and tilt. Sent to the joiners when
    /// it changes (user 2026-12-21: a puppet made on a joiner never ran its own tick, so its model floated, turned
    /// backwards; MTF keep their facing in the model, not the body).</summary>
    static Node3D? ObjOf(Node3D n)
    {
        var t = n.GetType();
        if (!_objOf.TryGetValue(t, out var f))
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            for (var tt = t; tt != null && f == null; tt = tt.BaseType) f = tt.GetField("_obj", F);
            if (f != null && !typeof(Node3D).IsAssignableFrom(f.FieldType)) f = null;
            _objOf[t] = f;
        }
        return f?.GetValue(n) is Node3D o && IsInstanceValid(o) ? o : null;
    }
    static readonly Dictionary<System.Type, FieldInfo?> _objOf = new();
    readonly Dictionary<Node3D, Transform3D> _objSent = new();

    static bool Near(Transform3D a, Transform3D b) => a.Origin.DistanceSquaredTo(b.Origin) < 1e-6f
        && (a.Basis.X - b.Basis.X).LengthSquared() < 1e-6f && (a.Basis.Y - b.Basis.Y).LengthSquared() < 1e-6f && (a.Basis.Z - b.Basis.Z).LengthSquared() < 1e-6f;

    static (FieldInfo? frame, MethodInfo? set) FrameOf(System.Type t)
    {
        if (_frameOf.TryGetValue(t, out var v)) return v;
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var fr = t.GetField("Frame", BindingFlags.Instance | BindingFlags.Public);
        if (fr?.FieldType != typeof(float)) fr = null;
        var set = t.GetMethod("SetFrameExt", F, new[] { typeof(float) }) ?? t.GetMethod("SetFrame", F, new[] { typeof(float) });
        return _frameOf[t] = (fr, set);
    }

    /// <summary>The NPCs the network keeps in step: the map's (two levels under the root, as the save scans), SCP-173
    /// and SCP-106, and the annex's people.</summary>
    List<Node3D> NetNpcs()
    {
        var list = new List<Node3D>();
        var seen = new HashSet<Node3D>();
        void Add(Node c) { if (c is Node3D n && c.GetType().Namespace == "ScpcbD.World.Npcs" && !n.IsQueuedForDeletion() && c.GetType().Name != "NpcDummy" && seen.Add(n)) list.Add(n); }
        foreach (var c in GetChildren()) { Add(c); foreach (var g in c.GetChildren()) Add(g); }
        if (ScpcbD.Annex.Annex.Current is { } ax) foreach (var h in ax.Humans) if (IsInstanceValid(h)) Add(h);
        return list;
    }

    CoopComms? _comms;

    void NetTick()
    {
        if (!CoopNet.Active || _reloading) return;   // a save loading: this game is on its way out
        CoopNet.Game = this;
        CoopSaveTick();
        if (!CoopNet.Active) return;   // left this tick (quit to the menu)
        if (CoopNet.IsHost) { HostHooks(); HostTick(); NetGiveTick(); NetGearTick(); CoopRoundHost(); NetPuzzleTick(); NetDebuffTick(); NetAfflTick(); NetPropShotTick(); NetFxTick(); NetGapsTick(); NetScpTick();
            SendDecals();
            if (_frames % 6 == 3) ScpcbD.Annex.AnnexRoomSync.Tick(_remotes.Values.Where(x => x.Pc != null && CoopNet.I?.Members.FirstOrDefault(m => m.Peer == x.Peer)?.InGame == true).Select(x => (x.Peer, x.Pc!)), (peer, b) => CoopNet.I?.SendEvent(b, peer), () => EvMirror);
            if (_frames % 10 == 5) ScpcbD.Game.Events.EventPropSync.Tick(_events, _remotes.Values.Where(x => x.Pc != null && CoopNet.I?.Members.FirstOrDefault(m => m.Peer == x.Peer)?.InGame == true).Select(x => x.Peer).ToList(), (peer, b) => CoopNet.I?.SendEvent(b, peer), EvEventProp); } else { ClientHooks(); ClientTick(); ClientJoinerTick(); SmoothPuppets((float)GetProcessDeltaTime()); ScpcbD.Annex.AnnexAble.NetTick(_puppets.Values, (float)GetProcessDeltaTime() * 70); NetInvCycleTick(); NetWalletCardTick(); NetAnnexShotTick(); NetTeslaTick(); NetBodyTick(); NetPuzzleTick(); NetDebuffTick(); NetAfflTick(); NetPropShotTick(); NetFxTick(); NetGapsTick(); if (!_wakeChecked) { _wakeChecked = true; _events.JoinerWakeAtStart(CoopNet.MySlot); } }
        SpectateTick();
        if (_comms == null || !IsInstanceValid(_comms)) AddChild(_comms = new CoopComms { Name = "CoopComms" });   // chat (T) and voice (X)
    }

    // ---------------------------------------------------------------- host

    sealed class Remote
    {
        public int Peer, Slot; public Vector3? Ears; public PlayerController? Pc; public Node[] Parts = System.Array.Empty<Node>(); public float[]? Last;
        /// <summary>Moved by the game here (EvMoved): their reports of where they were are ignored until they're there.</summary>
        public Vector3? MovedTo; public ulong MovedUntil;
    }
    readonly Dictionary<int, Remote> _remotes = new();
    readonly Dictionary<Node3D, ushort> _npcId = new();
    readonly Dictionary<Node3D, int> _lookSent = new();
    ushort _nextNpcId = 1;
    bool[] _doorOpen = System.Array.Empty<bool>(), _doorLocked = System.Array.Empty<bool>();

    public string NetSnapshotJson(int slot)
    {
        // NPCs Godot named itself ("@CharacterBody3D@81549": a load renames those) get real names first, so the joiner's
        // copies from the save carry the same ones and are matched to ours instead of made again
        int named = 0;
        foreach (var n in NetNpcs())
            if (n.Name.ToString().StartsWith("@") || n.Name.ToString().Contains('@')) { n.Name = $"{n.GetType().Name}_{n.GetInstanceId() % 1000000}"; named++; }
        if (named > 0 && CoopNet.Log) GD.Print($"[net] named {named} NPCs for the joiner");
        var s = BuildSnapshot(); ScpcbD.Annex.AnnexRoomSync.Packed();
        // theirs, not the host's: a fresh body beside the host and empty pockets (the host's items stay picked up)
        s.Player = new();
        s.Slots = s.Slots.Select(_ => -1).ToArray();
        s.Selected = -1;
        var side = _player.GlobalBasis.X * (0.8f * slot) + _player.GlobalBasis.Z * 0.6f;
        s.Pos = new[] { s.Pos[0] + side.X, s.Pos[1], s.Pos[2] + side.Z };
        // a player coming back (a co-op save, or left earlier): where they were
        if (CoopRecordFor(slot) is { } back) { s.Pos = back.Pos.ToArray(); s.Yaw = back.Yaw; s.Player = new(back.Player); s.Pitch = 0; }
        // someone new to this playthrough starts where a game does: SCP-173's chamber (user 2026-12-21)
        else if (SpawnSpot(slot) is { } st) { s.Pos = new[] { st.pos.X, st.pos.Y, st.pos.Z }; s.Yaw = st.yaw; s.Pitch = 0; }
        s.Name = "coop"; s.IsCoop = false; s.Coop = new();
        // the host's S-NAV marks are the host's own: the joiner's map starts empty (the global map comes over CoopNet)
        s.Statics.Remove("NavWp"); s.Statics.Remove("NavInk"); s.Statics.Remove("NavGlobal");
        return s.ToJson();
    }

    public void NetPeerReady(int peer, int slot, string name)
    {
        if (!_remotes.TryGetValue(peer, out var r)) _remotes[peer] = r = new Remote { Peer = peer, Slot = slot };
        ReleaseLateJoiner(peer);
        _objSent.Clear();   // the newcomer gets every model's placement   // a game already under way: in they come (else the loading screens wait for everyone)
        if (r.Pc == null)
        {
            var pc = new PlayerController { Name = $"NetPlayer{slot}", IsLocal = false, ProcessMode = ProcessModeEnum.Pausable };
            Players.Add(pc);
            AddChild(pc);
            PlayerAvatar.Attach(pc, name, CoopNet.I?.LookOf(slot));
            pc.Inv = new Inventory { Name = $"NetInventory{slot}", Player = pc, WorldItems = _facility.Items, ProcessMode = ProcessModeEnum.Pausable };
            AddChild(pc.Inv);
            pc.Act = new Interaction { Name = $"NetInteraction{slot}", Player = pc, Facility = _facility, Inventory = pc.Inv, ProcessMode = ProcessModeEnum.Pausable };
            AddChild(pc.Act);
            var melee = new Melee { Name = $"NetMelee{slot}", Player = pc, Interaction = pc.Act, Inventory = pc.Inv, ProcessMode = ProcessModeEnum.Pausable };
            var gun = new PlayerGun { Name = $"NetGun{slot}", Player = pc, Interaction = pc.Act, Inventory = pc.Inv, ProcessMode = ProcessModeEnum.Pausable };
            AddChild(melee); AddChild(gun);
            var side = _player.GlobalBasis.X * (0.8f * slot) + _player.GlobalBasis.Z * 0.6f;
            pc.Teleport(_player.GlobalPosition + side, _player.Rotation.Y);
            pc.Room = _player.Room;
            r.Pc = pc; r.Parts = new Node[] { pc.Inv, pc.Act, melee, gun };
            pc.NetTracked = true;
            pc.Threatened = () => UnderThreat(pc);   // its own (its stamina cap)
            ScpcbD.Game.Events.EventPropSync.Forget(peer);   // (all the events' props again, from scratch)   // what the game here does to their body goes to them (PlayerController.Nudge*)
            bool back = KeptKeyFor(slot) != null;
            CoopRestore(pc, name, slot);   // back from a save, or from leaving earlier
            if (!back && SpawnSpot(slot) is { } st)   // new to this playthrough: SCP-173's chamber (or a cell in the intro), as their snapshot said
            {
                bool cell = _events.IntroCell(slot) != null;
                pc.Teleport(st.pos, Mathf.DegToRad(st.yaw));
                pc.Room = cell ? _events.Find("173")?.Room : _facility.FindRoom("start");
                GD.Print($"[net] {name} is new to this game: starts {(cell ? "in a cell of the intro" : "in SCP-173's chamber")} at {st.pos:0.0}");
            }
        }
        GD.Print($"[net] {name}, player {slot + 1} (peer {peer}), is in the game");
        Messages.Show($"{name} joined the game.", 70 * 4);
        // everything they need to match their NPCs to ours, and the doors
        // all our NPCs as one (compressed) message, then the end marker: after it, their NPCs that aren't ours can go
        var all = NetNpcs().Select(AnnounceBytes).ToList();
        all.Add(new[] { EvAnnounceEnd });
        SendBatch(all, peer);
        SendDoorsAll(peer);
        ItemChanges(peer);   // every item, where it is now
        LeverChanges(peer);   // every lever
        Send079(peer); SendAble(peer);
        _invSent.Remove(peer); _deadSent.Remove(peer); _audioSent.Clear();
    }

    public void NetPeerLeft(int peer, string name, string key)
    {
        if (!_remotes.Remove(peer, out var r)) return;
        if (r.Pc != null && IsInstanceValid(r.Pc))   // kept for when they come back
        {
            var rec = CoopRecord(r.Pc, name, r.Slot);
            if (key.StartsWith("steam:")) rec.Steam = ulong.Parse(key[6..]);
            _coopKept[CoopNet.KeyOf(rec.Steam, name)] = rec;
        }
        if (r.Pc != null)
        {
            Players.Remove(r.Pc);
            foreach (var n in r.Parts) if (IsInstanceValid(n)) n.QueueFree();
            r.Pc.QueueFree();
        }
        Messages.Show($"{name} left the game.", 70 * 4);
    }

    /// <summary>A client's body and buttons: [x, y, z, yaw, pitch, crouch, blink, buttons, dragX, dragY].</summary>
    public void NetPlayerState(int peer, float[] s)
    {
        if (!IsInsideTree() || !_remotes.TryGetValue(peer, out var r) || r.Pc is not { } pc || s.Length < 10) return;   // not while this game is going
        var said = new Vector3(s[0], s[1], s[2]);
        if (r.MovedTo is { } mt)   // still on the way (their machine hasn't had the EvMoved yet)
        {
            if (said.DistanceTo(mt) < 1.5f || Time.GetTicksMsec() > r.MovedUntil) r.MovedTo = null;
            else said = pc.GlobalPosition;
        }
        if (pc.KillTimer >= 0)
        {
            var push = r.MovedTo == null && s.Length >= 17 && (int)s[16] == pc.PushEpoch ? pc.NudgePos - new Vector3(s[13], s[14], s[15]) : Vector3.Zero;
            pc.NetReport(said, s[6], s.Length >= 11 ? s[10] : null, push);
            pc.Velocity = Vector3.Zero;
            r.Ears = null;
        }
        else r.Ears = new Vector3(s[0], s[1], s[2]);   // dead, watching someone: where they hear from
        int b = (int)s[7];
        var cmd = pc.Cmd;
        cmd.HasLook = true;
        bool same = s.Length >= 19 && (int)s[16] == pc.PushEpoch;   // (else: a move's still on its way to them, with the view it gave them)
        if (same || s.Length < 19 || pc.KillTimer < 0) { cmd.Yaw = s[3] + (same ? pc.NudgeYaw - s[17] : 0); cmd.Pitch = s[4] + (same ? pc.NudgePitch - s[18] : 0); }
        cmd.UseHeld = (b & 1) != 0;
        cmd.UsePress |= (b & 2) != 0;   // kept until the body's next tick takes it
        cmd.Reload |= (b & 4) != 0;
        cmd.Sprint = (b & 8) != 0; cmd.BlinkTap |= (b & 16) != 0; cmd.FwdHeld = (b & 32) != 0;
        cmd.DragX += s[8]; cmd.DragY += s[9];
        if (s.Length >= 13) cmd.Stick = new Vector2(s[11], s[12]);
        pc.Cmd = cmd;
        pc.Crouch = s[5] > 0.5f;
        if (pc.KillTimer < 0) pc.BlinkTimer = s[6];   // their eyes, for SCP-173 (alive: NetReport)
        r.Last = s;
        if (CoopNet.Log && (b & 2) != 0)
        {
            var dn = _facility.Doors.Select((d, i) => (d, i)).OrderBy(t => t.d.GlobalPosition.DistanceTo(pc.GlobalPosition)).First();
            GD.Print($"[net] {CoopNet.I?.NameOf(r.Slot)} pressed use at {pc.GlobalPosition:0.00} yaw {s[3]:0.00} pitch {s[4]:0.00}; nearest door #{dn.i} at {dn.d.GlobalPosition:0.0} open {dn.d.Open}, the door they aim at: {pc.Act?.ClosestDoor?.GlobalPosition.ToString("0.0") ?? "none"}");
        }
    }

    void HostTick()
    {
        // NPCs appearing and going: looked for on the frames the world goes out, not on every one (perf 2026-12-22:
        // the scene scan was 7% of the host's time)
        bool send = _frames % 3 == 0;
        if (send) NpcsComeAndGo();
        // the lobby's players (and late joiners) get the game once it's up
        if (_frames >= 20 && !_loading) CoopNet.I!.SendGameToWaiting();
        if (!CoopNet.I!.AnyoneInGame) return;
        HostJoinerTick();
        // doors: changes now, everything once a second
        DoorChanges();
        if (_frames % 70 == 0) SendDoorsAll(0);
        // the world, ~23 times a second
        if (send) SendWorldNow(_liveNpcs, _liveNpcSet);
    }

    List<Node3D> _liveNpcs = new();
    HashSet<Node3D> _liveNpcSet = new();
    void NpcsComeAndGo()
    {
        var live = NetNpcs(); _liveNpcs = live;
        var liveSet = live.ToHashSet(); _liveNpcSet = liveSet;
        foreach (var gone in _npcId.Keys.Where(k => !liveSet.Contains(k)).ToList())
        {
            var id = _npcId[gone]; _npcId.Remove(gone);
            if (CoopNet.Log) GD.Print($"[net] npc #{id} gone ({(IsInstanceValid(gone) ? gone.Name + (gone.IsQueuedForDeletion() ? " freed" : " moved out") : "deleted")})");
            if (_remotes.Count > 0) CoopNet.I!.SendEvent(new[] { EvDespawn, (byte)(id & 255), (byte)(id >> 8) });
        }
        foreach (var n in live) if (!_npcId.ContainsKey(n)) { _npcId[n] = _nextNpcId++; if (_remotes.Any(r => r.Value.Pc != null)) Announce(n, 0); }
        // somebody's clothes, body or face changed (SCP-034, 035, 113, an event's): the joiners see it too. The annex's own are left
        // to their modules, which both machines run
        foreach (var n in live)
            if (n is ScpcbD.World.Npcs.NpcHuman h && (!_lookSent.TryGetValue(n, out int v) || v != h.LookVer))
            {
                bool first = !_lookSent.ContainsKey(n); _lookSent[n] = h.LookVer;
                if (!first && _remotes.Any(r => r.Value.Pc != null) && ScpcbD.Annex.Annex.Current?.Humans.Contains(h) != true) Announce(n, 0);
            }
        if (_frames % 2100 == 0) foreach (var k in _lookSent.Keys.Where(k => !liveSet.Contains(k)).ToList()) _lookSent.Remove(k);
    }

    void SendWorldNow(List<Node3D> live, HashSet<Node3D> liveSet)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(_frames);
        var players = new List<(int slot, PlayerController p)> { (0, _player) };
        foreach (var r in _remotes.Values) if (r.Pc != null && IsInstanceValid(r.Pc)) players.Add((r.Slot, r.Pc));
        w.Write((byte)players.Count);
        foreach (var (slot, p) in players)
        {
            w.Write((byte)slot);
            var g = p.GlobalPosition; w.Write(g.X); w.Write(g.Y); w.Write(g.Z);
            w.Write(p.Rotation.Y); w.Write(p.Camera.Rotation.X);
            w.Write((byte)((p.Crouch ? 1 : 0) | (p.KillTimer < 0 ? 2 : 0) | (p.BlinkTimer < 0 ? 4 : 0) | (p.PlayingDead ? 8 : 0)));
            // what they wear and carry, for the others to see on their body (PlayerGear)
            p.Gear = PlayerGear.Of(p, p == _player ? _inventory : p.Inv);
            w.Write((ushort)p.Gear);
        }
        w.Write((ushort)live.Count);
        foreach (var n in live)
        {
            w.Write(_npcId[n]);
            var g = n.GlobalPosition; w.Write(g.X); w.Write(g.Y); w.Write(g.Z);
            w.Write(n.Rotation.Y);
            var (fr, _) = FrameOf(n.GetType());
            w.Write(fr != null ? (float)fr.GetValue(n)! : -1f);
            var obj = ObjOf(n);
            bool objNew = obj != null && (!_objSent.TryGetValue(n, out var was) || !Near(was, obj.Transform) || _frames % 210 == 0);
            // 4: down (dead or knocked out) - a body a joined player can search shows them the hand
            bool down = n is ScpcbD.World.Npcs.NpcHuman dh ? dh.CanLoot : n is ScpcbD.World.Npcs.NpcMtf dm && dm.IsDead;
            w.Write((byte)((n.Visible ? 1 : 0) | (objNew ? 2 : 0) | (down ? 4 : 0) | (n is ScpcbD.World.Npcs.Npc173 { Caged: true } ? 8 : 0)));
            if (objNew)
            {
                var tr = obj!.Transform; _objSent[n] = tr;
                w.Write(tr.Basis.X.X); w.Write(tr.Basis.X.Y); w.Write(tr.Basis.X.Z);
                w.Write(tr.Basis.Y.X); w.Write(tr.Basis.Y.Y); w.Write(tr.Basis.Y.Z);
                w.Write(tr.Basis.Z.X); w.Write(tr.Basis.Z.Y); w.Write(tr.Basis.Z.Z);
                w.Write(tr.Origin.X); w.Write(tr.Origin.Y); w.Write(tr.Origin.Z);
            }
        }
        if (_frames % 700 == 0) foreach (var k in _objSent.Keys.Where(k => !IsInstanceValid(k) || !liveSet.Contains(k)).ToList()) _objSent.Remove(k);
        w.Flush();
        CoopNet.I!.SendWorld(ms.ToArray());
        _netSent++;
        if (CoopNet.Log && _netSent % 70 == 0) GD.Print($"[net] world #{_netSent}: {players.Count} players, {live.Count} npcs, {ms.Length} bytes | " + string.Join(" ", players.Select(x => $"p{x.slot} {x.p.GlobalPosition:0.0} room {x.p.Room?.Template.Name ?? "-"}")));
    }

    void Announce(Node3D n, int peer) { _objSent.Remove(n); CoopNet.I!.SendEvent(AnnounceBytes(n), peer); }

    byte[] AnnounceBytes(Node3D n)
    {
        if (!_npcId.TryGetValue(n, out var id)) _npcId[n] = id = _nextNpcId++;
        var json = System.Text.Json.JsonSerializer.Serialize(NpcSaves.SaveOne(n), new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(EvAnnounce); w.Write(id); w.Write(json);
        w.Flush();
        return ms.ToArray();
    }

    readonly HashSet<int> _doorGone = new();   // destroyed doors the joiners know of
    void DoorChanges()
    {
        int n = _facility.Doors.Count;
        if (_doorOpen.Length != n) { _doorOpen = new bool[n]; _doorLocked = new bool[n]; for (int i = 0; i < n; i++) { _doorOpen[i] = _facility.Doors[i].Open; _doorLocked[i] = _facility.Doors[i].Locked; } return; }
        for (int i = 0; i < n; i++)
        {
            var d = _facility.Doors[i];
            if (d.Open == _doorOpen[i] && d.Locked == _doorLocked[i] && (!d.Gone || _doorGone.Contains(i))) continue;
            if (d.Gone) _doorGone.Add(i);
            _doorOpen[i] = d.Open; _doorLocked[i] = d.Locked;
            if (CoopNet.Log) GD.Print($"[net] door #{i} now open {d.Open} locked {d.Locked} (f={_frames})");
            CoopNet.I!.SendEvent(new[] { EvDoor, (byte)(i & 255), (byte)((i >> 8) & 255), (byte)(i >> 16), (byte)((d.Open ? 1 : 0) | (d.Locked ? 2 : 0) | (d.Gone ? 4 : 0)) });
        }
    }

    void SendDoorsAll(int peer)
    {
        int n = _facility.Doors.Count;
        var e = new byte[5 + (n + 3) / 4];
        e[0] = EvDoorsAll; e[1] = (byte)(n & 255); e[2] = (byte)((n >> 8) & 255); e[3] = (byte)(n >> 16);
        for (int i = 0; i < n; i++)
        {
            var d = _facility.Doors[i];
            int bits = (d.Open ? 1 : 0) | (d.Locked ? 2 : 0);
            e[5 + i / 4] |= (byte)(bits << (2 * (i % 4)));
        }
        CoopNet.I!.SendEvent(e, peer);
        for (int i = 0; i < n; i++)
            if (_facility.Doors[i] is { Gone: true } g) CoopNet.I!.SendEvent(new[] { EvDoor, (byte)(i & 255), (byte)((i >> 8) & 255), (byte)(i >> 16), (byte)((g.Open ? 1 : 0) | (g.Locked ? 2 : 0) | 4) }, peer);
    }

    // ---------------------------------------------------------------- client

    readonly Dictionary<ushort, Node3D> _puppets = new();
    readonly HashSet<string> _puppetNames = new();   // names the host has announced (so a named NPC isn't taken by position)
    readonly Dictionary<int, PlayerController> _ghosts = new();
    bool _netReadySent, _announced;
    /// <summary>Test (--netstick=x,y): the movement keys a headless joiner holds.</summary>
    static readonly Vector2? TestStick = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netstick=")) is { } ns && ns[11..].Split(',') is { Length: 2 } xy ? new Vector2(float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture)) : null;
    int _sendButtons; float _sendDragX, _sendDragY;
    bool _useWasNet;
    DoorNode? _ndDoor;
    int _worldsGot;

    /// <summary>Client: no world simulation of its own (the host's arrives over the network).</summary>
    public static bool NetPuppet => CoopNet.IsClient;

    Vector3 _gaitLast;
    void ClientTick()
    {
        if (!_netReadySent && _frames >= 10) { _netReadySent = true; CoopNet.I!.SendReady(); GD.Print("[net] loaded: telling the host"); }
        // --netdoortest: stand at the nearest plain door's button and press it (test)
        if (CmdArgs.All.Contains("--netdoortest"))
        {
            if (_frames == 600)
            {
                _ndDoor = _facility.Doors.Where(d => d.Data.KeyCard == 0 && d.Data.Code == "" && !d.Open && !d.Locked && d.ButtonPicks[0] != null && !NetNpcs().Any(n => n.GlobalPosition.DistanceTo(d.GlobalPosition) < 6))
                    .OrderBy(d => d.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
                if (_ndDoor != null)
                {
                    var b0 = _ndDoor.ButtonPicks[0]!.GlobalPosition; var fz = _ndDoor.GlobalBasis.Z; var away = (fz * Mathf.Sign((b0 - _ndDoor.GlobalPosition).Dot(fz))) with { Y = 0 };
                    _player.Teleport((b0 + away.Normalized() * 0.45f * Units.BlitzToMeters) with { Y = _ndDoor.GlobalPosition.Y + 0.05f }, 0);
                    GD.Print($"[net] doortest: door #{_facility.Doors.IndexOf(_ndDoor)} at {_ndDoor.GlobalPosition:0.0} open {_ndDoor.Open}");
                }
            }
            if (_ndDoor != null && _frames > 600)
            {
                var d = _ndDoor.ButtonPicks[0]!.GlobalPosition - _player.Camera.GlobalPosition;
                _player.YawDeg = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)); _player.PitchDeg = -Mathf.RadToDeg(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()));
                if (_frames == 660) _sendButtons |= 3;
                if (_frames is 659 or 760) GD.Print($"[net] doortest f={_frames}: door open here {_ndDoor.Open}");
            }
        }
        // --netkeypadtest[=PNG]: stand at the nearest keypad door's panel, click it (a real mouse press and release), and
        // say whether the keypad screen came up
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netkeypadtest")) is { } kpt)
        {
            if (_frames == 600)
            {
                _ndDoor = _facility.Doors.Where(d => d.Data.Code != "" && d.ButtonPicks[0] != null).OrderBy(d => d.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
                if (_ndDoor != null)
                {
                    var b0 = _ndDoor.ButtonPicks[0]!.GlobalPosition; var fz = _ndDoor.GlobalBasis.Z; var away = (fz * Mathf.Sign((b0 - _ndDoor.GlobalPosition).Dot(fz))) with { Y = 0 };
                    _player.Teleport((b0 + away.Normalized() * 0.45f * Units.BlitzToMeters) with { Y = _ndDoor.GlobalPosition.Y + 0.05f }, 0);
                    GD.Print($"[net] keypadtest: door #{_facility.Doors.IndexOf(_ndDoor)} code {_ndDoor.Data.Code} at {_ndDoor.GlobalPosition:0.0}");
                }
            }
            if (_ndDoor != null && _frames > 600 && _frames < 700)
            {
                var d = _ndDoor.ButtonPicks[0]!.GlobalPosition - _player.Camera.GlobalPosition;
                _player.YawDeg = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)); _player.PitchDeg = Mathf.RadToDeg(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()));
            }
            if (_ndDoor != null && _frames == 680)
            {
                GD.Print($"[net] keypadtest: aiming at door {(_interaction.ClosestDoor == null ? "none" : "#" + _facility.Doors.IndexOf(_interaction.ClosestDoor))}, mouse {Input.MouseMode}");
                var press = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = GetViewport().GetVisibleRect().Size / 2 };
                Input.ParseInputEvent(press);
            }
            if (_ndDoor != null && _frames == 684) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = GetViewport().GetVisibleRect().Size / 2 });
            if (_ndDoor != null && _frames == 720)
            {
                GD.Print($"[net] keypadtest: keypad open {_keypad.IsOpen}");
                if (kpt.Contains('=')) GetViewport().GetTexture().GetImage().SavePng(kpt[(kpt.IndexOf('=') + 1)..]);
            }
        }
        // --netwalk: walk forward for a few seconds (test)
        // --netgait (test): walk 6 s, sprint 6 s, back up 4 s, stop; --netshot-at=F:PNG screenshots
        if (CmdArgs.All.Contains("--netgait"))
        {
            if (_frames == 300)
            {
                // face the longest clear way (16 directions, at chest height), so there's room to walk and sprint
                var from = _player.GlobalPosition + Vector3.Up * 0.5f; float best = -1, bestYaw = 0;
                for (int k = 0; k < 16; k++)
                {
                    float yaw = k * Mathf.Tau / 16; var dir = new Vector3(-Mathf.Sin(yaw), 0, -Mathf.Cos(yaw));
                    var hit = GetWorld3D().DirectSpaceState.Cast(Ray.Q(from, from + dir * 40f, 1));
                    float d = hit.Count > 0 ? from.DistanceTo((Vector3)hit["position"]) : 40f;
                    if (d > best) { best = d; bestYaw = yaw; }
                }
                _player.Teleport(_player.GlobalPosition, bestYaw);
                GD.Print($"[gait] facing the clearest way: {best:0.0} m");
                Input.ActionPress("move_forward");
            }
            if (_frames == 720) KeyBinds.TestSprint = true;
            if (_frames == 1140) { KeyBinds.TestSprint = false; Input.ActionRelease("move_forward"); Input.ActionPress("move_back"); }
            if (_frames == 1420) Input.ActionRelease("move_back");
            if (_frames % 35 == 0 && _frames >= 300 && _frames <= 1500) { var mv = _player.GlobalPosition - _gaitLast; mv.Y = 0; _gaitLast = _player.GlobalPosition; GD.Print($"[gait] me: CurrSpeed {_player.CurrSpeed:0.000} moved {mv.Length() / Units.BlitzToMeters / 35:0.000}/tick stamina {_player.Stamina:0}"); }
        }
        foreach (var a in CmdArgs.All.Where(a => a.StartsWith("--netshot-at=")))
            if (a[13..].Split(':', 2) is { Length: 2 } parts && int.TryParse(parts[0], out int f) && f == _frames) GetViewport().GetTexture().GetImage().SavePng(parts[1]);
        if (CmdArgs.All.Contains("--netwalk")) { if (_frames == 300) Input.ActionPress("move_forward"); if (_frames == 500) Input.ActionRelease("move_forward"); }
        // NPCs the host doesn't have (our own spawners, an event's extras) go, once the host has told us its own
        if (_announced && _frames % 70 == 35)
        {
            var mine = _puppets.Values.ToHashSet();
            int freed = 0;
            foreach (var n in NetNpcs()) if (!mine.Contains(n)) { n.QueueFree(); freed++; }
            if (freed > 0 && CoopNet.Log) GD.Print($"[net] freed {freed} NPCs the host doesn't have");
        }
        // my body and buttons, every other tick (presses held until sent)
        bool down = Input.IsMouseButtonPressed(MouseButton.Left) && Input.MouseMode == Input.MouseModeEnum.Captured && !Menus.Paused(GetTree());
        if (down) _sendButtons |= 1;
        if (down && !_useWasNet) _sendButtons |= 2;
        _useWasNet = down;
        if (Input.IsKeyPressed(Key.R) && Input.MouseMode == Input.MouseModeEnum.Captured) _sendButtons |= 4;
        if (KeyBinds.Held("sprint")) _sendButtons |= 8;   // (keys some SCPs watch: SCP-015/016/065 sprinting, 046 blinking, 092 walking)
        if (Input.IsActionJustPressed(Sn.Of("blink"))) _sendButtons |= 16;
        if (Input.IsActionPressed(Sn.Of("move_forward"))) _sendButtons |= 32;
        _sendDragX += _interaction.LastMouseDx; _sendDragY += _interaction.LastMouseDy;
        if (_frames % 2 != 0) return;
        var g = Spectating ? _specCam!.GlobalPosition : _player.GlobalPosition;   // dead and watching: my ears are the camera
        var stick = Menus.Paused(GetTree()) || CoopComms.Typing ? Vector2.Zero : TestStick ?? Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        CoopNet.I!.SendState(new[] { g.X, g.Y, g.Z, _player.Rotation.Y, _player.Camera.Rotation.X, _player.Crouch ? 1f : 0f, _player.BlinkTimer, _sendButtons, _sendDragX, _sendDragY, _player.Stamina, stick.X, stick.Y, _pushDone.X, _pushDone.Y, _pushDone.Z, _pushEpoch, _yawDone, _pitchDone });
        _sendButtons = down ? 1 : 0; _sendDragX = _sendDragY = 0;
    }

    public void NetWorld(byte[] data)
    {
        if (_facility == null || _player == null || !IsInstanceValid(_player)) return;
        _worldsGot++;
        using var r = new BinaryReader(new MemoryStream(data));
        int frame = r.ReadInt32();
        int np = r.ReadByte();
        for (int i = 0; i < np; i++)
        {
            int slot = r.ReadByte();
            var pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            float yaw = r.ReadSingle(), pitch = r.ReadSingle();
            int flags = r.ReadByte();
            var gear = (GearBits)r.ReadUInt16();
            if (slot == CoopNet.MySlot) continue;   // my own body is mine
            var gp = Ghost(slot);
            gp.GlobalPosition = pos; gp.Velocity = Vector3.Zero;
            var cmd = gp.Cmd; cmd.HasLook = true; cmd.Yaw = yaw; cmd.Pitch = pitch; gp.Cmd = cmd;
            gp.Crouch = (flags & 1) != 0; gp.PlayingDead = (flags & 8) != 0;   // SCP-156
            gp.Gear = gear;
            // dead: their body lies there (the avatar's dead pose)
            if ((flags & 2) != 0) { if (_ghostDead.Add(gp)) { gp.KillTimer = Mathf.Min(gp.KillTimer, -1); GD.Print($"[net] {CoopNet.I?.NameOf(slot)} died"); } }
            else if (_ghostDead.Remove(gp)) gp.KillTimer = 0;
        }
        int nn = r.ReadUInt16();
        for (int i = 0; i < nn; i++)
        {
            ushort id = r.ReadUInt16();
            var pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            float rot = r.ReadSingle(), fr = r.ReadSingle();
            int vf = r.ReadByte();
            bool vis = (vf & 1) != 0;
            Transform3D? objT = null;
            if ((vf & 2) != 0)
            {
                var bx = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                var by = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                var bz = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                objT = new Transform3D(new Basis(bx, by, bz), new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
            }
            if (!_puppets.TryGetValue(id, out var n) || !IsInstanceValid(n)) continue;
            if (objT is { } ot && ObjOf(n) is { } po) po.Transform = ot;
            n.Visible = vis;
            if (n is ScpcbD.World.Npcs.Npc173 p173) p173.ShowCage((vf & 8) != 0);
            bool down = (vf & 4) != 0;
            if (n is ScpcbD.World.Npcs.NpcHuman dh) { if (dh.CanLoot != down) { dh.IsDead = down; if (!down) dh.KnockedOut = 0; } }
            else if (n is ScpcbD.World.Npcs.NpcMtf dm) dm.IsDead = down;
            // glided to between the host's words (~23 a second), not jumped (user 2026-12-21: NPCs near a joined player
            // moved strangely) - a big jump (a teleport, a respawn) goes at once
            if (!_smooth.TryGetValue(n, out var sm) || pos.DistanceTo(n.GlobalPosition) > 3f)
            {
                _smooth[n] = new Smooth { From = pos, To = pos, RotFrom = rot, RotTo = rot, FrFrom = fr, FrTo = fr, T = 1 };
                PlacePuppet(n, pos, rot, fr);
            }
            else
            {
                var (ff, _) = FrameOf(n.GetType());
                sm.From = n.GlobalPosition; sm.To = pos; sm.RotFrom = n.Rotation.Y; sm.RotTo = rot;
                sm.FrFrom = ff != null ? (float)ff.GetValue(n)! : fr; sm.FrTo = fr; sm.T = 0;
                if (n is ScpcbD.World.Npcs.NpcHuman && (sm.FrFrom >= 1000) != (fr >= 1000)) sm.FrFrom = fr;   // (getting up is counted from 1000: NpcHuman.Rise)
            }
        }
        // the time between the host's words, for the gliding
        ulong nowUs = Time.GetTicksUsec();
        if (_lastWorldUs != 0) _worldGap = Mathf.Lerp(_worldGap, Mathf.Clamp((nowUs - _lastWorldUs) / 1e6f, 0.01f, 0.25f), 0.2f);
        _lastWorldUs = nowUs;
        if (CoopNet.Log && _worldsGot % 70 == 0) GD.Print($"[net] world from host f={frame}: {np} players, {nn} npcs ({_puppets.Count} matched here) | me {_player.GlobalPosition:0.0} | " + string.Join(" ", _ghosts.Select(kv => $"p{kv.Key} {kv.Value.GlobalPosition:0.0}")));
    }

    sealed class Smooth { public Vector3 From, To; public float RotFrom, RotTo, FrFrom, FrTo, T; }
    readonly Dictionary<Node3D, Smooth> _smooth = new();
    float _worldGap = 3f / 70f; ulong _lastWorldUs;
    static readonly bool SmoothLog = System.Array.IndexOf(CmdArgs.All, "--netsmoothlog") >= 0;
    Node3D? _slNode; Vector3 _slLast;

    static void PlacePuppet(Node3D n, Vector3 pos, float rot, float fr)
    {
        n.GlobalPosition = pos;
        n.Rotation = new Vector3(n.Rotation.X, rot, n.Rotation.Z);
        if (fr >= 0 && FrameOf(n.GetType()) is { frame: { } ff, set: var set })
        {
            ff.SetValue(n, fr);
            set?.Invoke(n, new object[] { fr });
        }
        if (n is ScpcbD.World.Npcs.NpcHuman hp) hp.PuppetPose();
    }

    /// <summary>Joined player, each frame: the puppets part of the way from where they were to where the host last
    /// said (its animation frame too, when it runs on without wrapping round); far ones only when the word comes.</summary>
    void SmoothPuppets(float dt)
    {
        if (_smooth.Count == 0) return;
        var cam = _player.Camera.GlobalPosition;
        if (SmoothLog && _frames == 690 && _smooth.Where(kv => kv.Key.Visible && kv.Value.From.DistanceTo(kv.Value.To) > 0.02f).Select(kv => kv.Key).FirstOrDefault() is { } walker)
        {
            _player.Teleport(walker.GlobalPosition + Vector3.Up * 0.1f, 0);
            _slNode = walker; _slLast = walker.GlobalPosition;
        }
        if (SmoothLog && _frames is > 700 and < 760)
        {
            if (_slNode == null || !IsInstanceValid(_slNode))
                _slNode = _smooth.Where(kv => kv.Key.Visible && kv.Value.From.DistanceTo(kv.Value.To) > 0.02f && kv.Key.GlobalPosition.DistanceTo(cam) < 45).OrderBy(kv => kv.Key.GlobalPosition.DistanceTo(cam)).Select(kv => kv.Key).FirstOrDefault();
            if (_slNode != null) { GD.Print($"[net] smooth f={_frames}: {_slNode.Name} moved {_slNode.GlobalPosition.DistanceTo(_slLast) * 100:0.0} cm at {_slNode.GlobalPosition.DistanceTo(cam):0} m gap {_worldGap * 1000:0} ms"); _slLast = _slNode.GlobalPosition; }
        }
        foreach (var (n, s) in _smooth.ToList())
        {
            if (!IsInstanceValid(n)) { _smooth.Remove(n); continue; }
            if (s.T >= 1) continue;
            s.T = Mathf.Min(1, s.T + dt / _worldGap);
            if (n.GlobalPosition.DistanceSquaredTo(cam) > 50 * 50) { s.T = 1; PlacePuppet(n, s.To, s.RotTo, s.FrTo); continue; }
            float fr = s.FrTo < 0 ? -1 : s.FrTo >= s.FrFrom && s.FrTo - s.FrFrom < 20 ? Mathf.Lerp(s.FrFrom, s.FrTo, s.T) : s.FrTo;
            PlacePuppet(n, s.From.Lerp(s.To, s.T), Mathf.LerpAngle(s.RotFrom, s.RotTo, s.T), fr);
        }
    }

    PlayerController Ghost(int slot)
    {
        if (_ghosts.TryGetValue(slot, out var g) && IsInstanceValid(g)) return g;
        g = new PlayerController { Name = $"NetPlayer{slot}", IsLocal = false, ProcessMode = ProcessModeEnum.Pausable };
        Players.Add(g);
        AddChild(g);
        PlayerAvatar.Attach(g, CoopNet.I?.NameOf(slot) ?? "", CoopNet.I?.LookOf(slot));
        _ghosts[slot] = g;
        GD.Print($"[net] {CoopNet.I?.NameOf(slot)} (player {slot + 1}) appears here");
        return g;
    }

    public void NetEvent(byte[] e)
    {
        if (_facility == null || e.Length == 0) return;
        switch (e[0])
        {
            case EvAnnounce:
            {
                using var r = new BinaryReader(new MemoryStream(e, 1, e.Length - 1));
                ushort id = r.ReadUInt16();
                var s = System.Text.Json.JsonSerializer.Deserialize<NpcSaves.NpcSave>(r.ReadString(), new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
                if (s != null) Claim(id, s);
                break;
            }
            case EvAnnounceEnd:
                _announced = true;
                if (CoopNet.Log) GD.Print($"[net] the host's NPCs are all here: {_puppets.Count}");
                break;
            case EvDespawn:
            {
                ushort id = (ushort)(e[1] | (e[2] << 8));
                if (_puppets.Remove(id, out var n) && IsInstanceValid(n)) n.QueueFree();
                if (CoopNet.Log) GD.Print($"[net] npc #{id} despawned by the host");
                break;
            }
            case EvDoorsAll:
            {
                int n = e[1] | (e[2] << 8) | (e[3] << 16);
                for (int i = 0; i < n && i < _facility.Doors.Count; i++)
                {
                    int bits = (e[5 + i / 4] >> (2 * (i % 4))) & 3;
                    SetDoor(_facility.Doors[i], (bits & 1) != 0, (bits & 2) != 0);
                }
                break;
            }
            case EvDoor:
            {
                int i = e[1] | (e[2] << 8) | (e[3] << 16);
                if (i < _facility.Doors.Count) { if ((e[4] & 4) != 0) _facility.Doors[i].Dissolve(); SetDoor(_facility.Doors[i], (e[4] & 1) != 0, (e[4] & 2) != 0); }
                if (CoopNet.Log) GD.Print($"[net] door #{i} from host: open {(e[4] & 1) != 0} -> here {(i < _facility.Doors.Count ? _facility.Doors[i].Open : false)} (f={_frames})");
                break;
            }
            default:
                JoinerEvent(e);
                break;
        }
    }

    static void SetDoor(DoorNode d, bool open, bool locked)
    {
        d.Locked = locked;
        if (d.Open != open) d.Open = open;
    }

    /// <summary>The host's NPC <paramref name="id"/>: ours of the same type and name (the nearest if several), made
    /// from its record if we have none; frozen - the host's stream moves it.</summary>
    void Claim(ushort id, NpcSaves.NpcSave s)
    {
        if (_puppets.TryGetValue(id, out var have) && IsInstanceValid(have)) { NpcSaves.Dress(have, s); return; }   // (told again: a new look)
        _puppetNames.Add(s.Name);
        var at = new Vector3(s.Pos[0], s.Pos[1], s.Pos[2]);
        var taken = _puppets.Values.ToHashSet();
        var same = NetNpcs().Where(x => !taken.Contains(x) && x.GetType().FullName == s.Type).ToList();
        var n = same.Where(x => x.Name == s.Name).OrderBy(x => x.GlobalPosition.DistanceSquaredTo(at)).FirstOrDefault()
            // names that don't carry over (made by the annex from the seed, or auto-named): the one of its kind standing there
            ?? same.Where(x => x.GlobalPosition.DistanceTo(at) < 1.5f && !_puppetNames.Contains(x.Name)).OrderBy(x => x.GlobalPosition.DistanceSquaredTo(at)).FirstOrDefault()
            // an annex person both machines built, whose name Godot made up ("SCP-114" is also its room's) and who walked off before we were ready
            ?? (s.Props.TryGetValue("DisplayName", out var dn) && dn != "" ? same.OfType<ScpcbD.World.Npcs.NpcHuman>().Where(x => x.DisplayName == dn && !_puppetNames.Contains(x.Name) && ScpcbD.Annex.Annex.Current?.Humans.Contains(x) == true).OrderBy(x => x.GlobalPosition.DistanceSquaredTo(at)).FirstOrDefault() : null);
        bool made = false;
        if (n == null) { n = NpcSaves.SpawnOne(this, _events, s); made = n != null; }
        if (n == null) { GD.PrintErr($"[net] can't make the host's NPC {s.Name} ({s.Type})"); return; }
        NpcSaves.Dress(n, s);
        n.ProcessMode = ProcessModeEnum.Disabled;   // a puppet: the host runs it
        n.GlobalPosition = at;
        _puppets[id] = n;
        if (CoopNet.Log) GD.Print($"[net] npc #{id} {s.Name} ({s.Type.Split('.').Last()}) {(made ? "made" : "matched")}");
    }

    /// <summary>A joining player's screen until the host's game arrives.</summary>
    bool _joinWait;
    void JoinWaitScreen()
    {
        _joinWait = true;
        var layer = new CanvasLayer();
        AddChild(layer);
        var bg = new ColorRect { Color = Colors.Black, AnchorRight = 1, AnchorBottom = 1 };
        layer.AddChild(bg);
        var label = new Label { AnchorRight = 1, AnchorBottom = 1, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeFontSizeOverride("font_size", 28);
        layer.AddChild(label);
        var t = new Timer { WaitTime = 0.25, Autostart = true };
        t.Timeout += () => label.Text = "CO-OP\n\n" + (CoopNet.I?.Status is { Length: > 0 } st ? st : "starting...") + "\n\nEsc to give up";
        AddChild(t);
        GD.Print("[net] waiting for the host's game");
    }

    public override void _Input(InputEvent e)
    {
        if (_inMenu && _joinWait && e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { CoopNet.Leave(); PauseMenu.QuitToMenu(GetTree()); }
    }

    /// <summary>The host left: back to the menu.</summary>
    public void NetHostLost()
    {
        Messages.Show("The host closed the game.", 70 * 5);
        var tree = GetTree();
        tree.CreateTimer(3).Timeout += () => PauseMenu.QuitToMenu(tree);
    }
}
