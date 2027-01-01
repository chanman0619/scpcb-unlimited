using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.Net;

/// <summary>
/// Co-op over the network (user 2026-12-20: co-op up to 4, host-authoritative; "in the style of a lobby where one
/// player creates a lobby and other players can join it"). Lives at /root/CoopNet, outside the game scene, so it
/// survives scene reloads (menu -> game). Transport, lobby and handshake; the game side is
/// <see cref="ScpcbD.Game.GameRoot"/>'s Net partial (snapshot, remote players, NPCs, doors).
///
/// The lobby: the host makes one from the menu's CO-OP page (it's announced on the local network, and anyone can
/// type the host's address); players join it, set READY, and the host picks the seed and difficulty and presses
/// START. The host's game loads, then each player is sent it as a save and loads it. Joining a lobby whose game has
/// started drops the player straight into the game.
///
/// Command line: --host[=port] (host straight into a game), --join=ip[:port] (join one);
///   with --lobby both open the menu's lobby instead; tests: --autoready, --autostart=N (all N players ready),
///   --name=NAME.
/// </summary>
public partial class CoopNet : Node
{
    public const int DefaultPort = 27960, BeaconPort = 27961, MaxPlayers = 4;
    public const string Proto = "scpcbu-coop-34";   // 34: v0.32.3 (doors wrecked open, who opens button doors, up to 50 of each faction); 33: v0.32.2 (map layout 25, the catwalk routes, how people get up); 32: v0.32.1 (the way people walk worked out afresh); 31: v0.32 (how SCP-079 stands, its plug put back); 30: v0.31 (map layout 23: sub-levels, SCP-198 to 200, lift panels); 29: v0.30 (map layout 22: SCP-188 to 197); 28: v0.29 (map layout 21, event rooms, blows shown); 27: v0.28 (map layout 20, players' numbers in effects, SCP-180 on heads); 26: v0.27.1 (vest slots, population); 25: map layout 19; 24: map layout 18; 23: v0.26.1 (people's looks, SCP-031 meshes by name); 22: SCP-167 to 172 and 174 to 177, map layout 17; 19: v0.25 (SCP-156 to 165, map layout 14); 18: v0.24.2 (SCP-049 kneeling, the chambers' dead staff in the game a joiner gets); 17: v0.24.1 (breached SCPs keep their place in the game a joiner gets); 16: v0.24 (SCP-146 to 155, map layout 13); 15: v0.23.1 (people arriving, SCP-035's way out, SCP-049 at a body); 14: v0.23 (SCP-136 to 145, map layout 12); 13: v0.22 (SCP-125 to 135, map layout 11); 12: v0.21.4 (destroyed doors, a tram lever per zone, map layout 10, the intercom in its turn); 11: v0.21.3 (SCP-294's keypad for joined players, passing effects); 10: v0.21.2 (pushes told as a running total and answered, things removed from a room); 9: v0.21.1 (SCP-012's box has other parts); 8: v0.21 (map layout 9, a joined player's movement keys in their state); 7: Able drawn for joiners, loose annex creatures placed by the world; 6: v0.19.2 (loading together, caged SCP-173 and SCP-079 in the packets); 5: map layout 7 (new checkpoints: an older version would build another map); 4: v0.18.2 (the Reloading RPC)
    public static CoopNet? I { get; private set; }
    public static bool IsHost => I?._host == true;
    public static bool IsClient => I?._client == true;
    public static bool Active => I != null && (I._host || I._client);
    /// <summary>Client: the host's game has arrived and been loaded (the scene was reloaded with it).</summary>
    public static bool HasSnapshot { get; private set; }
    /// <summary>My player number (0 = the host, 1..3).</summary>
    public static int MySlot { get; private set; }
    public static bool Log => CmdArgs.All.Contains("--netlog");

    /// <summary>The game scene, while one is up and talking to the network.</summary>
    public static INetGame? Game;
    static INetGame? LiveGame => Game is GodotObject g && GodotObject.IsInstanceValid(g) ? Game : null;

    bool _host, _client;
    string _ip = "127.0.0.1";
    int _port = DefaultPort;
    MultiplayerPeer? _peer;
    // Steam (SteamNet / SteamPeer): the host makes a Steam lobby and is reached by Steam ID through Valve's relay;
    // a player connects to the Steam lobby's owner (or, testing on one PC, to an IP with Steam's protocol)
    bool _steam, _steamPublic;
    ulong _steamHost;
    int _steamTestPort;
    /// <summary>This lobby goes through Steam.</summary>
    public bool ViaSteam => _steam;
    public string Status { get; private set; } = "";
    /// <summary>Set when the network ended on its own (host gone, refused, unreachable): what the menu shows.</summary>
    public static string LastError = "";

    // ---------------------------------------------------------------- the lobby

    public sealed class Member
    {
        public int Peer, Slot; public string Name = ""; public bool Ready; public bool InGame;
        /// <summary>How they look (CoopLook as text: the lobby's CHARACTER customizer).</summary>
        public string Look = "";
        /// <summary>Their Steam account (the host's list, over Steam; 0 otherwise).</summary>
        public ulong Steam;
        /// <summary>What a co-op save knows them by (user 2026-12-21): their Steam account, or their name off Steam.</summary>
        public string Key => KeyOf(Steam, Name);
    }
    public static string KeyOf(ulong steam, string name) => steam != 0 ? "steam:" + steam : name;
    /// <summary>The co-op save key of the player in this slot (the host).</summary>
    public string KeyOf(int slot) => Members.FirstOrDefault(m => m.Slot == slot)?.Key ?? $"Player {slot + 1}";
    public ulong SteamOf(int slot) => Members.FirstOrDefault(m => m.Slot == slot)?.Steam ?? 0;
    /// <summary>Everyone in the lobby, the host first (peer 1). The host's list; clients get copies.</summary>
    public readonly List<Member> Members = new();
    public string LobbyName = "";
    public string Seed = "";
    public int Difficulty;
    /// <summary>The people the host's game starts with (the lobby's population; spawned once, on the host).</summary>
    public int PopClassD = 8, PopGuards = 6, PopScientists = 8;
    /// <summary>The lobby's INTRO box: the game starts in the cell block (GameSettings.CoopIntro on the host).</summary>
    public bool Intro;
    /// <summary>The host has started (or is starting) the game: joining now goes straight in.</summary>
    public bool Started;
    public static string MyName = "";
    readonly HashSet<int> _awaitingGame = new();   // host: peers to send the game once it has loaded
    public event Action? Changed;

    public static CoopNet? HostLobby(SceneTree tree, string name, int port = DefaultPort, bool startedAlready = false)
    {
        Leave();
        var n = new CoopNet { Name = "CoopNet", ProcessMode = ProcessModeEnum.Always, _host = true, _port = port, Started = startedAlready };
        n.LobbyName = name;
        I = n;
        tree.Root.CallDeferred(Node.MethodName.AddChild, n);
        return n._host ? n : null;
    }

    public static CoopNet? JoinLobby(SceneTree tree, string address)
    {
        Leave();
        var n = new CoopNet { Name = "CoopNet", ProcessMode = ProcessModeEnum.Always, _client = true };
        var spec = address.Trim();
        int c = spec.LastIndexOf(':');
        if (c > 0 && int.TryParse(spec[(c + 1)..], out var jp)) { n._ip = spec[..c]; n._port = jp; } else n._ip = spec;
        if (n._ip == "") n._ip = "127.0.0.1";
        I = n;
        tree.Root.CallDeferred(Node.MethodName.AddChild, n);
        return n._client ? n : null;
    }

    /// <summary>Host through Steam: a Steam lobby (friends only, or public) and Valve's relay. <paramref name="testPort"/>
    /// &gt; 0 also listens on that UDP port (Steam's protocol), for testing two games on one PC.</summary>
    public static CoopNet? HostSteam(SceneTree tree, string name, bool isPublic, int testPort = 0)
    {
        if (!SteamNet.Ensure(tree)) { LastError = "Steam: " + SteamNet.InitError; return null; }
        Leave();
        var n = new CoopNet { Name = "CoopNet", ProcessMode = ProcessModeEnum.Always, _host = true, _steam = true, _steamPublic = isPublic, _steamTestPort = testPort };
        n.LobbyName = name;
        I = n;
        tree.Root.CallDeferred(Node.MethodName.AddChild, n);
        return n;
    }

    /// <summary>Join a Steam host: by their Steam ID (after entering their Steam lobby), or - testing - by IP.</summary>
    public static CoopNet? JoinSteam(SceneTree tree, ulong host, string testIp = "", int testPort = 0)
    {
        if (!SteamNet.Ensure(tree)) { LastError = "Steam: " + SteamNet.InitError; return null; }
        Leave(keepSteamLobby: true);
        var n = new CoopNet { Name = "CoopNet", ProcessMode = ProcessModeEnum.Always, _client = true, _steam = true, _steamHost = host, _ip = testIp, _port = testPort };
        I = n;
        tree.Root.CallDeferred(Node.MethodName.AddChild, n);
        return n;
    }

    /// <summary>Close the network: the lobby or the game ends for everyone if I'm the host.</summary>
    public static void Leave() => Leave(false);

    static void Leave(bool keepSteamLobby)
    {
        HasSnapshot = false; MySlot = 0; EndEarly();
        if (I == null) return;
        ChatLog.Clear();
        var n = I;
        I = null;
        if (n._steam && !keepSteamLobby) SteamNet.I?.LeaveLobby();
        n._beacon?.Close();
        n.CloseInternet();
        if (n._peer != null) { n._peer.Close(); if (n.IsInsideTree()) n.Multiplayer.MultiplayerPeer = null; }
        n.QueueFree();
    }

    /// <summary>From the game's _Ready: host or join from the command line (once per run).</summary>
    public static void Ensure(SceneTree tree)
    {
        if (I != null || _cmdDone) return;
        _cmdDone = true;
        MyName = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--name="))?[7..] ?? MyName;
        string? host = CmdArgs.All.FirstOrDefault(a => a == "--host" || a.StartsWith("--host="));
        string? join = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--join="));
        bool lobby = CmdArgs.All.Contains("--lobby");
        // Steam (tests): --steamhost [--steampublic] [--steamtestport=N]; --steamjoin=<host Steam ID>; --steamjoinip=ip:port
        string? sj = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--steamjoin=")), sji = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--steamjoinip="));
        int tp = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--steamtestport=")) is { } tps ? int.Parse(tps[16..]) : 0;
        if (CmdArgs.All.Contains("--steamhost"))
        {
            string ln = (MyName == "" ? "Host" : MyName) + "'s lobby";
            HostSteam(tree, ln, CmdArgs.All.Contains("--steampublic"), tp);
            if (!lobby && I != null) I.Started = true;
            // test (v0.18.1): close that lobby after 3 s and host another, as a player backing out and hosting again
            if (CmdArgs.All.Contains("--steamrehost"))
                tree.CreateTimer(3).Timeout += () => { GD.Print("[net] test: closing the lobby and hosting again"); Leave(); HostSteam(tree, ln, false, tp); };
            return;
        }
        if (sj != null && ulong.TryParse(sj[12..], out var sid)) { JoinSteam(tree, sid); return; }
        if (sji != null) { var spec = sji[14..]; int c = spec.LastIndexOf(':'); JoinSteam(tree, 0, spec[..c], int.Parse(spec[(c + 1)..])); return; }
        if (host != null) HostLobby(tree, (MyName == "" ? "Host" : MyName) + "'s lobby", host.Length > 7 && int.TryParse(host[7..], out var hp) ? hp : DefaultPort, startedAlready: !lobby);
        else if (join != null) JoinLobby(tree, join[7..]);
    }
    static bool _cmdDone;

    public override void _Ready()
    {
        if (MyName == "") MyName = "Player";
        Voice.Ensure(GetTree());   // voice in the lobby too
        var enet = _steam ? null : new ENetMultiplayerPeer();
        var steam = _steam ? new SteamPeer() : null;
        _peer = (MultiplayerPeer?)enet ?? steam;
        var mp = Multiplayer;
        if (_host)
        {
            var err = steam != null ? steam.Host(_steamTestPort) : enet!.CreateServer(_port, MaxPlayers - 1);
            if (err != Error.Ok) { Fail(steam != null ? $"could not host through Steam: {steam.LastError}" : $"could not host on port {_port} ({err}): is another game already hosting?"); return; }
            mp.MultiplayerPeer = _peer;
            mp.PeerConnected += id => { if (I != this) return; Patient(enet?.GetPeer((int)id)); if (Log) GD.Print($"[net] peer {id} connected"); };
            mp.PeerDisconnected += id => { if (I == this) PeerGone((int)id); };   // the tree's one API: a closed lobby's handlers stay hooked (v0.18.1)
            Members.Add(new Member { Peer = 1, Slot = 0, Name = MyName, Ready = true, InGame = Started, Look = MyLook });
            MySlot = 0;
            if (steam != null) { Status = "hosting through Steam"; SteamNet.I?.CreateLobby(LobbyName, _steamPublic); }
            else { Status = $"hosting on port {_port}"; StartBeacon(); }
        }
        else
        {
            string where = steam == null ? $"{_ip}:{_port}" : _port > 0 ? $"{_ip}:{_port} (Steam test)" : "the host through Steam";
            var err = steam == null ? enet!.CreateClient(_ip, _port) : _port > 0 ? steam.ConnectIp(_ip, _port) : steam.ConnectSteam(_steamHost);
            if (err != Error.Ok) { Fail($"could not connect to {where} ({err})"); return; }
            mp.MultiplayerPeer = _peer;
            mp.ConnectedToServer += () => { if (I != this) return; Patient(enet?.GetPeer(1)); Status = "connected"; GD.Print("[net] connected to host"); RpcId(1, MethodName.Hello, Proto, MyName); RpcId(1, MethodName.LookIs, MyLook); };
            mp.ConnectionFailed += () => { if (I == this) Fail($"could not reach {where}{(steam?.LastError is { Length: > 0 } se ? ": " + se : "")}"); };
            mp.ServerDisconnected += () =>
            {
                if (I != this) return;
                GD.Print("[net] host disconnected");
                var g = LiveGame;
                Fail(Started || HasSnapshot ? "the host closed the game" : "the host closed the lobby");
                g?.NetHostLost();
            };
            Status = $"connecting to {where}";
        }
        GD.Print("[net] " + Status);
    }

    void Fail(string why)
    {
        Status = why; LastError = why;
        GD.PrintErr("[net] " + why);
        _host = _client = false;
        Changed?.Invoke();
        Callable.From(Leave).CallDeferred();
    }

    /// <summary>A joining player's machine is busy for ~15 s building the map (no packets answered): the link has to
    /// wait that out instead of timing out (ENet's default gave up mid-load).</summary>
    static void Patient(ENetPacketPeer? p) => p?.SetTimeout(0, 60000, 120000);

    // ---------------------------------------------------------------- handshake + lobby

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Hello(string proto, string name)
    {
        if (!_host) return;
        int peer = Multiplayer.GetRemoteSenderId();
        if (proto != Proto) { GD.Print($"[net] peer {peer} has {proto}, this is {Proto}: refused"); Refuse(peer, "a different version of the game"); return; }
        name = Clean(name);
        ulong steamId = _peer is SteamPeer sp && sp.SteamIds.TryGetValue(peer, out var sid) ? sid : 0;
        // the same Steam account again while its old connection hasn't timed out yet (their game crashed or their line
        // dropped, and they came straight back): the old one is gone - so they're back as themselves, with their pockets,
        // afflictions and place, not a stranger "Name (2)" (user 2026-12-21). On one PC's test port every game shares one
        // account: there the name has to match too.
        if (steamId != 0 && Members.FirstOrDefault(m => m.Steam == steamId && (m.Name == name || !SameAccountTest)) is { } stale)
        {
            GD.Print($"[net] {stale.Name} is back on a new connection: the old one (peer {stale.Peer}) is dropped");
            int old = stale.Peer;
            PeerGone(old);
            try { _peer?.DisconnectPeer(old); } catch (System.Exception ex) { GD.PushWarning($"[net] dropping peer {old}: {ex.Message}"); }
        }
        if (Members.Count >= MaxPlayers) { Refuse(peer, "the lobby is full"); return; }
        int slot = Enumerable.Range(1, MaxPlayers - 1).First(s => Members.All(m => m.Slot != s));
        if (Members.Any(m => m.Name == name)) name += $" ({slot + 1})";
        Members.Add(new Member { Peer = peer, Slot = slot, Name = name, Steam = steamId });
        GD.Print($"[net] {name} (peer {peer}{(steamId != 0 ? $", Steam {steamId}" : "")}) joined the lobby as player {slot + 1}");
        RpcId(peer, MethodName.YouAre, slot);
        if (Started) _awaitingGame.Add(peer);
        Broadcast();
    }

    /// <summary>Tests on one PC (--steamtestport): every game is the same Steam account.</summary>
    static readonly bool SameAccountTest = CmdArgs.All.Any(a => a.StartsWith("--steamtestport=") || a.StartsWith("--steamjoinip="));

    void Refuse(int peer, string why)
    {
        RpcId(peer, MethodName.Refused, why);
        // give the message a moment to leave, then drop them
        GetTree().CreateTimer(1).Timeout += () => { if (_peer != null && _host) _peer.DisconnectPeer(peer); };
    }

    static string Clean(string s)
    {
        s = new string(s.Where(ch => !char.IsControl(ch)).ToArray()).Trim();
        if (s.Length > 15) s = s[..15];
        return s == "" ? "Player" : s;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Refused(string why) => Fail("refused: " + why);

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void YouAre(int slot) { MySlot = slot; Status = "in the lobby"; }

    void PeerGone(int peer)
    {
        var m = Members.FirstOrDefault(x => x.Peer == peer);
        Members.RemoveAll(x => x.Peer == peer);
        _awaitingGame.Remove(peer);
        GD.Print($"[net] {(m?.Name ?? "peer " + peer)} left");
        LiveGame?.NetPeerLeft(peer, m?.Name ?? "A player", m?.Key ?? "");
        Broadcast();
    }

    /// <summary>Host: the lobby as it stands, to everyone.</summary>
    public void Broadcast()
    {
        if (!_host) return;
        Changed?.Invoke();
        if (_steam) SteamNet.I?.UpdateLobby(Members.Count, Started);
        if (!IsInsideTree() || Multiplayer.MultiplayerPeer == null) return;   // not up yet: _Ready's own comes later
        var parts = new List<string> { LobbyName, Seed, Difficulty.ToString(), Started ? "1" : "0", PopClassD.ToString(), PopGuards.ToString(), PopScientists.ToString(), Intro ? "1" : "0" };
        foreach (var m in Members) parts.Add($"{m.Peer}\u001f{m.Slot}\u001f{m.Name}\u001f{(m.Ready ? 1 : 0)}\u001f{(m.InGame ? 1 : 0)}\u001f{m.Look}");
        var s = string.Join("\u001e", parts);
        foreach (var p in Multiplayer.GetPeers()) RpcId(p, MethodName.Lobby, s);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Lobby(string s)
    {
        var parts = s.Split('\u001e');
        LobbyName = parts[0]; Seed = parts[1]; Difficulty = int.Parse(parts[2]); Started = parts[3] == "1";
        PopClassD = int.Parse(parts[4]); PopGuards = int.Parse(parts[5]); PopScientists = int.Parse(parts[6]); Intro = parts[7] == "1";
        Members.Clear();
        foreach (var p in parts.Skip(8))
        {
            var f = p.Split('\u001f');
            Members.Add(new Member { Peer = int.Parse(f[0]), Slot = int.Parse(f[1]), Name = f[2], Ready = f[3] == "1", InGame = f[4] == "1", Look = f.Length > 5 ? f[5] : "" });
        }
        Changed?.Invoke();
    }

    public Member? Me => IsInsideTree() && Multiplayer.MultiplayerPeer != null ? Members.FirstOrDefault(m => m.Peer == Multiplayer.GetUniqueId()) : null;
    public static string Address => I == null ? "" : $"{I._ip}:{I._port}";
    public int Port => _port;
    public string NameOf(int slot) => Members.FirstOrDefault(m => m.Slot == slot)?.Name ?? $"Player {slot + 1}";

    /// <summary>This machine's player's look (GameSettings.CoopLook, test: --look=F;SKIN;UNIFORM;FACE).</summary>
    public static string MyLook => ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--coopsk=")) is { } l ? l[9..] : ScpcbD.Core.GameSettings.CoopLook;
    public ScpcbD.Player.CoopLook LookOf(int slot) => ScpcbD.Player.CoopLook.Parse(Members.FirstOrDefault(m => m.Slot == slot)?.Look ?? "");

    /// <summary>The look changed in the customizer: the host's own goes straight in, a joiner tells the host.</summary>
    /// <summary>Host: a player's look changed in play (SCP-113); everyone's told.</summary>
    public void ChangeLook(int slot, string look)
    {
        if (!_host || Members.FirstOrDefault(m => m.Slot == slot) is not { } m || m.Look == look) return;
        m.Look = look; GD.Print($"[net] {m.Name} looks: {look}"); Broadcast();
    }

    public void SetLook(string look)
    {
        if (_host) { if (Members.FirstOrDefault(m => m.Peer == 1) is { } me) { me.Look = look; Broadcast(); } }
        else if (_client) RpcId(1, MethodName.LookIs, look);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void LookIs(string look)
    {
        if (!_host) return;
        var m = Members.FirstOrDefault(x => x.Peer == Multiplayer.GetRemoteSenderId());
        if (m == null) return;
        m.Look = ScpcbD.Player.CoopLook.Parse(look).ToString();
        GD.Print($"[net] {m.Name} looks: {m.Look}");
        Broadcast();
    }

    /// <summary>Client: READY on or off.</summary>
    public void SetReady(bool on) { if (_client) RpcId(1, MethodName.ReadyIs, on); }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void ReadyIs(bool on)
    {
        if (!_host) return;
        var m = Members.FirstOrDefault(x => x.Peer == Multiplayer.GetRemoteSenderId());
        if (m == null) return;
        m.Ready = on;
        Broadcast();
    }

    /// <summary>Host: the seed, difficulty and population the players see while they wait.</summary>
    public void SetSettings(string seed, int difficulty)
    {
        int d = GameSettings.PopClassD, g = GameSettings.PopGuards, sc = GameSettings.PopScientists;
        bool intro = GameSettings.CoopIntro;
        if (!_host || (seed == Seed && difficulty == Difficulty && d == PopClassD && g == PopGuards && sc == PopScientists && intro == Intro)) return;
        Seed = seed; Difficulty = difficulty; PopClassD = d; PopGuards = g; PopScientists = sc; Intro = intro;
        Broadcast();
    }

    public bool AllReady => Members.Count > 1 && Members.All(m => m.Ready);

    /// <summary>Host: START. My game loads; everyone else is sent it when it has.</summary>
    /// <param name="header">What the map is made from (GameRoot.CoopHeader): the joiners build it while the host does.</param>
    public void StartGame(string header = "")
    {
        if (!_host) return;
        Started = true;
        foreach (var m in Members) if (m.Peer != 1) _awaitingGame.Add(m.Peer);
        Members.First(m => m.Peer == 1).InGame = true;
        Broadcast();
        foreach (var p in Multiplayer.GetPeers()) RpcId(p, MethodName.Starting, header);
        GD.Print($"[net] starting the game for {Members.Count} players: seed '{Seed}', difficulty {Difficulty}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Starting(string header) { Started = true; Status = "the host is loading the game..."; Changed?.Invoke(); BeginEarly(header); }

    /// <summary>Client: the save header of the game the host is loading, while this machine builds the same map at the
    /// same time (load time, 2026-12-22: a joiner only started once the host had finished, so every start took two loads
    /// end to end). The game itself still comes with Welcome and goes on over the built map (GameRoot.LoadInStages).</summary>
    public static ScpcbD.Game.SaveData? Early { get; private set; }
    /// <summary>The host's game, arrived while the map was being built (Early).</summary>
    public static string EarlyGame { get; private set; } = "";
    public static void EndEarly() { Early = null; EarlyGame = ""; }

    void BeginEarly(string header)
    {
        if (!_client || header == "" || CmdArgs.All.Contains("--net-noearly") || ScpcbD.Game.SaveData.FromJson(header) is not { } h) return;
        Early = h; EarlyGame = "";
        HasSnapshot = true;
        GD.Print($"[net] building the host's map while it loads: seed '{h.Seed}'");
        LaunchJoined($"user://coop/join_{OS.GetProcessId()}.json");
    }

    void LaunchJoined(string path)
    {
        GameSettings.Launch = true; GameSettings.LaunchLoad = path; GameSettings.LaunchName = "coop";
        GameSettings.BackToMenu = false;
        ScpcbD.Core.Menus.Reset();
        GetTree().Paused = false;
        GetTree().ReloadCurrentScene();
    }

    /// <summary>Host, in the game: loading the save again (quick load, or LOAD GAME after dying). Everyone comes too:
    /// each joiner is sent the reloaded game, as at the start (v0.18.1: the host reloaded alone, its loading screen
    /// waited on a player still in the old game, and they never had the new one).</summary>
    public void HostReloading(string header = "")
    {
        if (!_host) return;
        Game = null;   // the old game has a frame left: it mustn't send out its own half-freed world (the new one takes over)
        foreach (var m in Members) if (m.Peer != 1) { m.InGame = false; _awaitingGame.Add(m.Peer); }
        Broadcast();
        foreach (var p in Multiplayer.GetPeers()) RpcId(p, MethodName.Reloading, header);
        GD.Print($"[net] the host is loading the save: {Members.Count - 1} other player(s) get it too");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Reloading(string header)
    {
        Status = "the host is loading the save...";
        GD.Print("[net] the host is loading the save: waiting for it");
        ScpcbD.Core.Messages.Show("The host is loading the saved game...", 70 * 30);
        Changed?.Invoke();
        BeginEarly(header);
    }

    /// <summary>Host, from the game once it has loaded: the game to everyone waiting for it.</summary>
    public void SendGameToWaiting()
    {
        if (!_host || _awaitingGame.Count == 0 || LiveGame is not { } g) return;
        foreach (var peer in _awaitingGame.ToList())
        {
            _awaitingGame.Remove(peer);
            var m = Members.FirstOrDefault(x => x.Peer == peer);
            if (m == null) continue;
            var json = g.NetSnapshotJson(m.Slot);
            var raw = System.Text.Encoding.UTF8.GetBytes(json);
            var gz = raw.Compress(FileAccess.CompressionMode.GZip);
            GD.Print($"[net] sending the game to {m.Name} (player {m.Slot + 1}): {raw.Length / 1024} KB ({gz.Length / 1024} KB sent)");
            RpcId(peer, MethodName.Welcome, m.Slot, raw.Length, gz);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Welcome(int slot, int rawLen, byte[] gz)
    {
        MySlot = slot;
        var json = System.Text.Encoding.UTF8.GetString(gz.Decompress(rawLen, FileAccess.CompressionMode.GZip));
        // a file of this game's own (two games on one PC wrote the same one), read back before it's loaded: a file that can't
        // be read left the joiner on a map of its own, falling through the host's floors (2026-12-22)
        string path = $"user://coop/join_{OS.GetProcessId()}.json";
        DirAccess.MakeDirRecursiveAbsolute("user://coop");
        foreach (var old in DirAccess.GetFilesAt("user://coop"))
            if (old.StartsWith("join") && old.EndsWith(".json") && Time.GetUnixTimeFromSystem() - FileAccess.GetModifiedTime("user://coop/" + old) > 86400) DirAccess.RemoveAbsolute("user://coop/" + old);
        using (var f = FileAccess.Open(path, FileAccess.ModeFlags.Write)) f?.StoreString(json);
        if (ScpcbD.Game.SaveData.Read(path) == null) { Fail("the host's game could not be saved here to load it (is the disk full?)"); return; }
        GD.Print($"[net] joined as player {slot + 1}: loading the host's game ({rawLen / 1024} KB)");
        HasSnapshot = true;
        Status = "loading the host's game";
        if (Early != null) { EarlyGame = path; return; }   // its map is being built here already: the loading screen takes it
        LaunchJoined(path);
    }

    /// <summary>Client: the host's game is loaded here; the host can bring this player in.</summary>
    public void SendReady() { if (_client) RpcId(1, MethodName.JoinerReady, MySlot); }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void JoinerReady(int slot)
    {
        if (!_host) return;
        int peer = Multiplayer.GetRemoteSenderId();
        var m = Members.FirstOrDefault(x => x.Peer == peer);
        if (m == null) return;
        m.InGame = true;
        LiveGame?.NetPeerReady(peer, m.Slot, m.Name);
        Broadcast();
        // the S-NAV global map so far: mine and everyone's
        RpcId(peer, MethodName.NavDown, 0, ScpcbD.Game.NavWaypoints.MineGlobal());
        foreach (var (s, l) in ScpcbD.Game.NavWaypoints.Others)
            if (s != m.Slot) RpcId(peer, MethodName.NavDown, s, ScpcbD.Game.NavWaypoints.Pack(l.wp, l.ink));
    }

    // ---------------------------------------------------------------- traffic

    /// <summary>Client -> host: this player's body and buttons.</summary>
    public void SendState(float[] s) { if (_client) RpcId(1, MethodName.PState, s); }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = 1)]
    void PState(float[] s) { if (_host) LiveGame?.NetPlayerState(Multiplayer.GetRemoteSenderId(), s); }

    /// <summary>Host -> clients in the game: everyone's bodies and the NPCs, many times a second.</summary>
    public void SendWorld(byte[] w) { if (_host) foreach (var m in Members) if (m.Peer != 1 && m.InGame) RpcId(m.Peer, MethodName.World, w); }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = 2)]
    void World(byte[] w) => LiveGame?.NetWorld(w);

    /// <summary>Host -> clients in the game (or one): reliable events - NPCs coming and going, doors.</summary>
    public void SendEvent(byte[] e, int peer = 0)
    {
        if (!_host) return;
        // a big one goes compressed (the NPC records and item lists came to 330 KB at once, which overflowed the
        // joiner's receive buffer and stalled the reliable channel for 25 s while ENet resent with longer and longer waits)
        if (e.Length > 1024)
        {
            var gz = e.Compress(FileAccess.CompressionMode.GZip);
            var z = new byte[gz.Length + 5];
            z[0] = Packed; System.BitConverter.GetBytes(e.Length).CopyTo(z, 1); gz.CopyTo(z, 5);
            e = z;
        }
        _evOut++; _evOutBytes += e.Length;
        if (peer != 0) RpcId(peer, MethodName.Event, e);
        else foreach (var m in Members) if (m.Peer != 1 && m.InGame) RpcId(m.Peer, MethodName.Event, e);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 3)]
    void Event(byte[] e)
    {
        _evIn++; _evBytes += e.Length;
        if (e.Length > 5 && e[0] == Packed) e = e[5..].Decompress(System.BitConverter.ToInt32(e, 1), FileAccess.CompressionMode.GZip);
        LiveGame?.NetEvent(e);
    }
    const byte Packed = 255;
    int _evIn; long _evBytes; int _evOut; long _evOutBytes;

    public bool AnyoneInGame => Members.Any(m => m.Peer != 1 && m.InGame);

    /// <summary>Host -> one player: what's about them alone (health, what they wear), often; lost ones don't matter.</summary>
    public void SendPersonal(int peer, byte[] b) { if (_host) RpcId(peer, MethodName.Personal, b); }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = 4)]
    void Personal(byte[] b) => LiveGame?.NetPersonal(b);

    /// <summary>Client -> host: a command (an inventory action, I died...).</summary>
    public void SendCommand(byte[] b) { if (_client) RpcId(1, MethodName.Command, b); }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 3)]
    void Command(byte[] b) { if (_host) LiveGame?.NetCommand(Multiplayer.GetRemoteSenderId(), b); }

    // ---------------------------------------------------------------- chat and voice (user 2026-12-20: T and X)

    /// <summary>A chat line, from a player's slot (shown by CoopComms).</summary>
    public static event Action<int, string, string>? ChatReceived;
    /// <summary>The chat so far (the lobby's and the game's: one conversation), newest last.</summary>
    public sealed class ChatLine { public int Slot; public string Name = "", Text = ""; public double At; }
    public static readonly List<ChatLine> ChatLog = new();

    static void Logged(int slot, string name, string text)
    {
        ChatLog.Add(new ChatLine { Slot = slot, Name = name, Text = text, At = Time.GetTicksMsec() / 1000.0 });
        if (ChatLog.Count > 60) ChatLog.RemoveAt(0);
        ChatReceived?.Invoke(slot, name, text);
    }
    /// <summary>A piece of someone's voice (slot, 16 kHz mu-law): played where they stand.</summary>
    public static event Action<int, byte[]>? VoiceReceived;

    public static string CleanChat(string t)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char c in t) if (!char.IsControl(c)) sb.Append(c);
        var s = sb.ToString().Trim();
        return s.Length > 150 ? s[..150] : s;
    }

    /// <summary>A chat line to everyone in the game (the host passes a joiner's on).</summary>
    public void SendChat(string text)
    {
        text = CleanChat(text);
        if (text == "") return;
        if (_client) { RpcId(1, MethodName.ChatUp, text); return; }
        if (_host) ChatOut(0, text);
    }

    void ChatOut(int slot, string text)
    {
        string name = NameOf(slot);
        foreach (var m in Members) if (m.Peer != 1) RpcId(m.Peer, MethodName.ChatDown, slot, name, text);   // the lobby's and the game's alike
        GD.Print($"[chat] {name}: {text}");
        Logged(slot, name, text);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 3)]
    void ChatUp(string text)
    {
        if (!_host) return;
        var m = Members.FirstOrDefault(x => x.Peer == Multiplayer.GetRemoteSenderId());
        if (m == null || CleanChat(text) is not { Length: > 0 } t) return;
        ChatOut(m.Slot, t);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 3)]
    void ChatDown(int slot, string name, string text)
    {
        if (Log) GD.Print($"[chat] {name}: {text}");
        Logged(slot, name, CleanChat(text));
    }

    /// <summary>My voice: to the host, who plays it and passes it on (each listener's game makes it quieter with distance).</summary>
    public void SendVoice(byte[] b)
    {
        if (_client) RpcId(1, MethodName.VoiceUp, b);
        else if (_host) VoiceOut(0, b, 1);
    }

    void VoiceOut(int slot, byte[] b, int fromPeer)
    {
        // everyone (lobby or game): each listener's Voice keeps the lobby's and the game's apart
        foreach (var m in Members) if (m.Peer != 1 && m.Peer != fromPeer) RpcId(m.Peer, MethodName.VoiceDown, slot, b);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = 5)]
    void VoiceUp(byte[] b)
    {
        if (!_host || b.Length > 4096) return;
        int peer = Multiplayer.GetRemoteSenderId();
        var m = Members.FirstOrDefault(x => x.Peer == peer);
        if (m == null) return;
        VoiceReceived?.Invoke(m.Slot, b);
        VoiceOut(m.Slot, b, peer);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = 5)]
    void VoiceDown(int slot, byte[] b) => VoiceReceived?.Invoke(slot, b);

    // ---------------------------------------------------------------- the S-NAV global map (each player's own layer)

    /// <summary>My global-map marks changed: to everyone (the host passes a joiner's on).</summary>
    public void SendNav(string data)
    {
        if (_client) RpcId(1, MethodName.NavUp, data);
        else if (_host) foreach (var m in Members) if (m.Peer != 1 && m.InGame) RpcId(m.Peer, MethodName.NavDown, 0, data);
    }

    /// <summary>The host: a returning player's global layer from the co-op save - theirs to edit again, everyone's to see.</summary>
    public void NavRestore(int slot, string data)
    {
        if (!_host) return;
        ScpcbD.Game.NavWaypoints.SetOthers(slot, data);
        foreach (var m in Members)
            if (m.Peer != 1 && m.InGame)
            {
                if (m.Slot == slot) RpcId(m.Peer, MethodName.NavMine, data);
                else RpcId(m.Peer, MethodName.NavDown, slot, data);
            }
        if (Log) GD.Print($"[net] S-NAV global marks of {NameOf(slot)} back from the save: {data.Length} chars");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 3)]
    void NavMine(string data)
    {
        ScpcbD.Game.NavWaypoints.SetMineGlobal(data);
        GD.Print($"[net] my S-NAV global marks back from the save: {ScpcbD.Game.NavWaypoints.MineGlobal().Length} chars");
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 3)]
    void NavUp(string data)
    {
        if (!_host || data.Length > 400_000) return;
        int peer = Multiplayer.GetRemoteSenderId();
        var m = Members.FirstOrDefault(x => x.Peer == peer);
        if (m == null) return;
        ScpcbD.Game.NavWaypoints.SetOthers(m.Slot, data);
        foreach (var o in Members) if (o.Peer != 1 && o.Peer != peer && o.InGame) RpcId(o.Peer, MethodName.NavDown, m.Slot, data);
        if (Log) GD.Print($"[net] S-NAV global marks from {m.Name}: {data.Length} chars");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 3)]
    void NavDown(int slot, string data)
    {
        if (slot == MySlot) return;
        ScpcbD.Game.NavWaypoints.SetOthers(slot, data);
        if (Log) GD.Print($"[net] S-NAV global marks from {NameOf(slot)}: {data.Length} chars");
    }

    // ---------------------------------------------------------------- finding lobbies on the local network

    PacketPeerUdp? _beacon;
    double _beaconT;

    void StartBeacon()
    {
        _beacon = new PacketPeerUdp();
        _beacon.SetBroadcastEnabled(true);
        _beacon.SetDestAddress("255.255.255.255", BeaconPort);
    }

    double _dbgT;
    public override void _Process(double delta)
    {
        if (Log && (_dbgT += delta) > 5) { _dbgT = 0; GD.Print($"[net] {System.DateTime.Now:HH:mm:ss.fff} link: events in {_evIn} ({_evBytes / 1024} KB) out {_evOut} ({_evOutBytes / 1024} KB)"); }
        if (_beacon == null || !_host) return;
        _beaconT -= delta;
        if (_beaconT > 0) return;
        _beaconT = 1;
        var msg = string.Join("\u001e", Proto, _port.ToString(), LobbyName, Members.Count.ToString(), MaxPlayers.ToString(), Started ? "1" : "0");
        _beacon.PutPacket(System.Text.Encoding.UTF8.GetBytes(msg));
    }

    public override void _ExitTree() { if (I == this) I = null; _beacon?.Close(); }
}

/// <summary>The menu's list of lobbies heard on the local network (hosts announce theirs once a second).</summary>
public sealed class LobbyFinder
{
    public sealed record Found(string Address, int Port, string Name, int Players, int Max, bool Started, double Seen);
    readonly PacketPeerUdp _udp = new();
    readonly Dictionary<string, Found> _found = new();
    public bool Listening { get; }

    public LobbyFinder()
    {
        Listening = _udp.Bind(CoopNet.BeaconPort, "*") == Error.Ok;
        if (!Listening) GD.Print($"[net] can't listen for lobbies on port {CoopNet.BeaconPort} (another copy of the game is)");
    }

    public IReadOnlyList<Found> Poll()
    {
        double now = Time.GetTicksMsec() / 1000.0;
        while (Listening && _udp.GetAvailablePacketCount() > 0)
        {
            var data = _udp.GetPacket();
            string ip = _udp.GetPacketIP();
            var f = System.Text.Encoding.UTF8.GetString(data).Split('\u001e');
            if (f.Length < 6 || f[0] != CoopNet.Proto || !int.TryParse(f[1], out var port)) continue;
            _found[$"{ip}:{port}"] = new Found(ip, port, f[2], int.Parse(f[3]), int.Parse(f[4]), f[5] == "1", now);
        }
        foreach (var k in _found.Where(kv => now - kv.Value.Seen > 3.5).Select(kv => kv.Key).ToList()) _found.Remove(k);
        return _found.Values.OrderBy(v => v.Name).ToList();
    }

    public void Close() => _udp.Close();
}

/// <summary>What the network asks of the game scene.</summary>
public interface INetGame
{
    // host
    string NetSnapshotJson(int slot);
    void NetPeerReady(int peer, int slot, string name);
    void NetPeerLeft(int peer, string name, string key);
    void NetPlayerState(int peer, float[] s);
    void NetCommand(int peer, byte[] b);
    // client
    void NetWorld(byte[] w);
    void NetEvent(byte[] e);
    void NetPersonal(byte[] b);
    void NetHostLost();
}
