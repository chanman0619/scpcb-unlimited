using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using Steamworks;

namespace ScpcbD.Net;

/// <summary>
/// Godot's multiplayer (RPCs) over Steam's networking sockets (2026-12-20): to a host by Steam ID through Valve's relay
/// (no port forwarding, NAT punched by Steam), or - for testing on one PC, where both games are the same Steam user -
/// over plain IP with Steam's protocol. A drop-in for ENetMultiplayerPeer under CoopNet.
///
/// Each message is [channel][mode][seq:4][payload]. Steam's reliable messages arrive in order; its unreliable ones
/// may not, so "unreliable ordered" ones carry a sequence number per sender and channel and anything older than the
/// last one seen is dropped (as ENet does). The host numbers the players: a new connection gets its peer id in a
/// control message (channel 255), and only then counts as connected.
/// </summary>
public partial class SteamPeer : MultiplayerPeerExtension
{
    const byte Ctl = 255;
    const int Header = 6;
    bool _server;
    int _myId;
    ConnectionStatus _status = ConnectionStatus.Disconnected;
    HSteamListenSocket _listenP2P = HSteamListenSocket.Invalid, _listenIp = HSteamListenSocket.Invalid;
    HSteamNetPollGroup _poll = HSteamNetPollGroup.Invalid;
    HSteamNetConnection _toServer = HSteamNetConnection.Invalid;
    readonly Dictionary<int, HSteamNetConnection> _conns = new();
    readonly Dictionary<uint, int> _idOf = new();
    readonly Queue<Packet> _in = new();
    int _target, _channel;
    TransferModeEnum _mode = TransferModeEnum.Reliable;
    bool _refuse;
    readonly Dictionary<long, uint> _seqOut = new(), _seqIn = new();
    Callback<SteamNetConnectionStatusChangedCallback_t>? _statusCb;
    readonly IntPtr[] _msgs = new IntPtr[256];
    static readonly Random Rng = new();
    public string LastError = "";
    /// <summary>Who's at the other end of each connection (host: by peer id), for the log.</summary>
    public readonly Dictionary<int, ulong> SteamIds = new();

    struct Packet { public byte[] Data; public int From, Channel; public TransferModeEnum Mode; }

    static SteamPeer()
    {
        // generous: a joining player's game is busy ~15 s building the map
        GlobalInt(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_TimeoutConnected, 60000);
        GlobalInt(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_TimeoutInitial, 20000);
        GlobalInt(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_SendBufferSize, 8 * 1024 * 1024);
        // relay only: Steam never upgrades to a direct connection, so players never learn each other's IP addresses
        GlobalInt(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_P2P_Transport_ICE_Enable, Constants.k_nSteamNetworkingConfig_P2P_Transport_ICE_Enable_Disable);
    }

    /// <summary>The one-PC test mode (plain IP, both games the same Steam user): only ever switched on for it.</summary>
    static void AllowIpTest() => GlobalInt(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_IP_AllowWithoutAuth, 1);

    // the host lets in only players who are in its Steam lobby (anyone else who knows its Steam ID is turned away);
    // a joiner enters the lobby before connecting, but the host may hear of it a moment later, so new connections wait
    readonly Dictionary<uint, (HSteamNetConnection conn, ulong who, ulong since)> _pending = new();
    const ulong WaitMs = 10000;

    /// <summary>A global Steam networking setting (the SDK's SetGlobalConfigValueInt32, which the C# wrapper leaves out).</summary>
    static void GlobalInt(ESteamNetworkingConfigValue what, int value)
    {
        var h = GCHandle.Alloc(value, GCHandleType.Pinned);
        try { SteamNetworkingUtils.SetConfigValue(what, ESteamNetworkingConfigScope.k_ESteamNetworkingConfig_Global, IntPtr.Zero, ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32, h.AddrOfPinnedObject()); }
        finally { h.Free(); }
    }

    void Listen() => _statusCb ??= Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnStatus);

    // ---------------------------------------------------------------- setting up

    /// <summary>Host: reachable by Steam ID through the relay, and (with <paramref name="ipPort"/> &gt; 0) on that UDP port.</summary>
    public Error Host(int ipPort = 0)
    {
        Listen();
        _server = true; _myId = 1;
        _listenP2P = SteamNetworkingSockets.CreateListenSocketP2P(0, 0, null);
        if (ipPort > 0)
        {
            AllowIpTest();
            var addr = new SteamNetworkingIPAddr(); addr.Clear(); addr.m_port = (ushort)ipPort;
            _listenIp = SteamNetworkingSockets.CreateListenSocketIP(ref addr, 0, null);
            if (_listenIp == HSteamListenSocket.Invalid) { LastError = $"couldn't listen on UDP {ipPort}"; return Error.CantCreate; }
        }
        if (_listenP2P == HSteamListenSocket.Invalid) { LastError = "couldn't open the Steam listen socket"; return Error.CantCreate; }
        _poll = SteamNetworkingSockets.CreatePollGroup();
        _status = ConnectionStatus.Connected;
        GD.Print($"[steam] hosting (relay{(ipPort > 0 ? $", and UDP {ipPort} for testing" : "")})");
        return Error.Ok;
    }

    /// <summary>Client: to the host by their Steam ID (the relay).</summary>
    public Error ConnectSteam(ulong host)
    {
        Listen();
        var id = new SteamNetworkingIdentity(); id.SetSteamID(new CSteamID(host));
        _toServer = SteamNetworkingSockets.ConnectP2P(ref id, 0, 0, null);
        return Begin($"Steam user {host}");
    }

    /// <summary>Client, testing: to a host's UDP port with Steam's protocol.</summary>
    public Error ConnectIp(string ip, int port)
    {
        Listen();
        var addr = new SteamNetworkingIPAddr(); addr.Clear();
        AllowIpTest();
        if (!addr.ParseString($"{(ip == "localhost" ? "127.0.0.1" : ip)}:{port}")) { LastError = "bad address"; return Error.InvalidParameter; }
        _toServer = SteamNetworkingSockets.ConnectByIPAddress(ref addr, 0, null);
        return Begin($"{ip}:{port}");
    }

    Error Begin(string what)
    {
        _server = false; _myId = 0;
        if (_toServer == HSteamNetConnection.Invalid) { LastError = "couldn't start the connection"; return Error.CantConnect; }
        _status = ConnectionStatus.Connecting;
        GD.Print($"[steam] connecting to {what}");
        return Error.Ok;
    }

    // ---------------------------------------------------------------- Steam's connection events

    void OnStatus(SteamNetConnectionStatusChangedCallback_t s)
    {
        var conn = s.m_hConn;
        var state = s.m_info.m_eState;
        if (_status == ConnectionStatus.Disconnected && conn != _toServer) return;   // closed: someone else's now
        if (_server)
        {
            // Steam tells every listener about every connection: only ours (v0.18.1: a closed lobby's peer still took
            // joiners to a second lobby, each was "connected" twice, and its stale count soon said "full")
            bool mine = _accepted.Contains(conn.m_HSteamNetConnection) || _pending.ContainsKey(conn.m_HSteamNetConnection);
            if (!mine && state != ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting) return;
            switch (state)
            {
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting:
                    if (mine) break;
                    var ls = s.m_info.m_hListenSocket;
                    if (ls == HSteamListenSocket.Invalid || (ls != _listenP2P && ls != _listenIp)) return;
                    if (_refuse || _conns.Count + _pending.Count >= CoopNet.MaxPlayers - 1) { SteamNetworkingSockets.CloseConnection(conn, 0, "full", false); return; }
                    if (s.m_info.m_hListenSocket == _listenIp && _listenIp != HSteamListenSocket.Invalid) { Accept(conn); break; }   // the test port
                    _pending[conn.m_HSteamNetConnection] = (conn, s.m_info.m_identityRemote.GetSteamID64(), Time.GetTicksMsec());
                    CheckPending();
                    break;
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
                {
                    int id; do id = Rng.Next(2, int.MaxValue); while (_conns.ContainsKey(id));
                    _conns[id] = conn; _idOf[conn.m_HSteamNetConnection] = id;
                    SteamIds[id] = s.m_info.m_identityRemote.GetSteamID64();
                    var msg = new byte[Header + 4]; msg[0] = Ctl; BitConverter.GetBytes(id).CopyTo(msg, Header);
                    Send(conn, msg, true);
                    GD.Print($"[steam] player connected (peer {id}, Steam {SteamIds[id]})");
                    EmitSignal(MultiplayerPeer.SignalName.PeerConnected, (long)id);
                    break;
                }
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer:
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally:
                    _pending.Remove(conn.m_HSteamNetConnection);
                    _accepted.Remove(conn.m_HSteamNetConnection);
                    Drop(conn, s.m_info.m_szEndDebug);
                    break;
            }
        }
        else if (conn == _toServer)
        {
            if (state is ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer or ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally)
            {
                GD.Print($"[steam] connection to the host ended: {s.m_info.m_szEndDebug}");
                LastError = s.m_info.m_szEndDebug;
                SteamNetworkingSockets.CloseConnection(conn, 0, "", false);
                _toServer = HSteamNetConnection.Invalid;
                bool was = _status == ConnectionStatus.Connected;
                _status = ConnectionStatus.Disconnected;
                if (was) EmitSignal(MultiplayerPeer.SignalName.PeerDisconnected, 1L);
            }
        }
    }

    void Accept(HSteamNetConnection conn)
    {
        _accepted.Add(conn.m_HSteamNetConnection);
        SteamNetworkingSockets.AcceptConnection(conn);
        SteamNetworkingSockets.SetConnectionPollGroup(conn, _poll);
    }
    readonly HashSet<uint> _accepted = new();

    /// <summary>Waiting connections: in when their Steam user is in our lobby, away after <see cref="WaitMs"/>.</summary>
    void CheckPending()
    {
        if (_pending.Count == 0) return;
        ulong now = Time.GetTicksMsec();
        foreach (var (key, p) in new List<KeyValuePair<uint, (HSteamNetConnection conn, ulong who, ulong since)>>(_pending))
        {
            if (SteamNet.IsLobbyMember(p.who)) { _pending.Remove(key); Accept(p.conn); GD.Print($"[steam] {p.who} is in the lobby: letting them in"); }
            else if (now - p.since > WaitMs)
            {
                _pending.Remove(key);
                SteamNetworkingSockets.CloseConnection(p.conn, 0, "not in the lobby", false);
                GD.Print($"[steam] turned away Steam user {p.who}: not in this lobby");
            }
        }
    }

    void Drop(HSteamNetConnection conn, string why)
    {
        SteamNetworkingSockets.CloseConnection(conn, 0, "", false);
        if (!_idOf.Remove(conn.m_HSteamNetConnection, out int id)) return;
        _conns.Remove(id); SteamIds.Remove(id);
        GD.Print($"[steam] peer {id} left ({why})");
        EmitSignal(MultiplayerPeer.SignalName.PeerDisconnected, (long)id);
    }

    // ---------------------------------------------------------------- Godot's side

    public override void _Poll()
    {
        if (_status == ConnectionStatus.Disconnected) return;
        SteamAPI.RunCallbacks();   // connection events before the messages
        if (_server) CheckPending();
        while (true)
        {
            int n = _server ? SteamNetworkingSockets.ReceiveMessagesOnPollGroup(_poll, _msgs, _msgs.Length)
                            : _toServer == HSteamNetConnection.Invalid ? 0 : SteamNetworkingSockets.ReceiveMessagesOnConnection(_toServer, _msgs, _msgs.Length);
            if (n <= 0) break;
            for (int i = 0; i < n; i++)
            {
                var m = Marshal.PtrToStructure<SteamNetworkingMessage_t>(_msgs[i]);
                var data = new byte[m.m_cbSize];
                Marshal.Copy(m.m_pData, data, 0, m.m_cbSize);
                var conn = m.m_conn;
                SteamNetworkingMessage_t.Release(_msgs[i]);
                Receive(conn, data);
            }
            if (n < _msgs.Length) break;
        }
    }

    void Receive(HSteamNetConnection conn, byte[] data)
    {
        if (data.Length < Header) return;
        int from = _server ? (_idOf.TryGetValue(conn.m_HSteamNetConnection, out var f) ? f : 0) : 1;
        if (from == 0) return;
        byte ch = data[0];
        if (ch == Ctl)
        {
            if (_server || data.Length < Header + 4) return;
            _myId = BitConverter.ToInt32(data, Header);
            _status = ConnectionStatus.Connected;
            GD.Print($"[steam] connected: I'm peer {_myId}");
            EmitSignal(MultiplayerPeer.SignalName.PeerConnected, 1L);
            return;
        }
        var mode = (TransferModeEnum)data[1];
        if (mode == TransferModeEnum.UnreliableOrdered)
        {
            uint seq = BitConverter.ToUInt32(data, 2);
            long key = ((long)from << 8) | ch;
            if (_seqIn.TryGetValue(key, out var last) && (int)(seq - last) <= 0) return;   // older than one already had
            _seqIn[key] = seq;
        }
        var body = new byte[data.Length - Header];
        Buffer.BlockCopy(data, Header, body, 0, body.Length);
        _in.Enqueue(new Packet { Data = body, From = from, Channel = ch, Mode = mode });
    }

    public override int _GetAvailablePacketCount() => _in.Count;

    public override byte[] _GetPacketScript() => _in.Count == 0 ? Array.Empty<byte>() : _in.Dequeue().Data;

    // asked about the packet get_packet will return next (Godot reads the sender before the packet, as with ENet)
    public override int _GetPacketPeer() => _in.Count > 0 ? _in.Peek().From : 0;
    public override int _GetPacketChannel() => _in.Count > 0 ? _in.Peek().Channel : 0;
    public override TransferModeEnum _GetPacketMode() => _in.Count > 0 ? _in.Peek().Mode : TransferModeEnum.Reliable;

    public override Error _PutPacketScript(byte[] p)
    {
        if (_status != ConnectionStatus.Connected) return Error.Unconfigured;
        var msg = new byte[p.Length + Header];
        msg[0] = (byte)_channel; msg[1] = (byte)_mode;
        Buffer.BlockCopy(p, 0, msg, Header, p.Length);
        bool reliable = _mode == TransferModeEnum.Reliable;
        if (!_server) { Stamp(msg, 1); return Send(_toServer, msg, reliable); }
        var err = Error.Ok;
        foreach (var (id, conn) in _conns)
        {
            if (_target > 0 && id != _target) continue;
            if (_target < 0 && id == -_target) continue;
            Stamp(msg, id);
            var e = Send(conn, msg, reliable);
            if (e != Error.Ok) err = e;
        }
        return err;
    }

    /// <summary>"Unreliable ordered": the next sequence number for this receiver and channel.</summary>
    void Stamp(byte[] msg, int to)
    {
        if (_mode != TransferModeEnum.UnreliableOrdered) return;
        long key = ((long)to << 8) | msg[0];
        uint seq = _seqOut.TryGetValue(key, out var s) ? s + 1 : 1;
        _seqOut[key] = seq;
        BitConverter.GetBytes(seq).CopyTo(msg, 2);
    }

    static Error Send(HSteamNetConnection conn, byte[] msg, bool reliable)
    {
        var h = GCHandle.Alloc(msg, GCHandleType.Pinned);
        try
        {
            var r = SteamNetworkingSockets.SendMessageToConnection(conn, h.AddrOfPinnedObject(), (uint)msg.Length,
                reliable ? Constants.k_nSteamNetworkingSend_Reliable : Constants.k_nSteamNetworkingSend_UnreliableNoNagle, out _);
            if (r != EResult.k_EResultOK && CoopNet.Log) GD.PrintErr($"[steam] send of {msg.Length} bytes: {r}");
            return r == EResult.k_EResultOK ? Error.Ok : Error.Failed;
        }
        finally { h.Free(); }
    }

    public override int _GetMaxPacketSize() => 512 * 1024 - Header;
    public override int _GetUniqueId() => _myId;
    public override void _SetTargetPeer(int peer) => _target = peer;
    public override void _SetTransferChannel(int channel) => _channel = channel;
    public override int _GetTransferChannel() => _channel;
    public override void _SetTransferMode(TransferModeEnum mode) => _mode = mode;
    public override TransferModeEnum _GetTransferMode() => _mode;
    public override bool _IsServer() => _server;
    public override bool _IsServerRelaySupported() => true;
    public override ConnectionStatus _GetConnectionStatus() => _status;
    public override void _SetRefuseNewConnections(bool enable) => _refuse = enable;
    public override bool _IsRefusingNewConnections() => _refuse;

    public override void _DisconnectPeer(int peer, bool force)
    {
        if (!_server || !_conns.TryGetValue(peer, out var conn)) return;
        SteamNetworkingSockets.CloseConnection(conn, 0, "kicked", !force);
        _idOf.Remove(conn.m_HSteamNetConnection); _accepted.Remove(conn.m_HSteamNetConnection); _conns.Remove(peer); SteamIds.Remove(peer);
        EmitSignal(MultiplayerPeer.SignalName.PeerDisconnected, (long)peer);
    }

    public override void _Close()
    {
        foreach (var p in _pending.Values) SteamNetworkingSockets.CloseConnection(p.conn, 0, "closed", false);
        _pending.Clear();
        foreach (var c in _conns.Values) SteamNetworkingSockets.CloseConnection(c, 0, "closed", true);
        _conns.Clear(); _idOf.Clear(); SteamIds.Clear(); _accepted.Clear();
        _statusCb?.Dispose(); _statusCb = null;   // Steam's callbacks are global: a closed peer stops hearing them
        if (_toServer != HSteamNetConnection.Invalid) SteamNetworkingSockets.CloseConnection(_toServer, 0, "closed", true);
        _toServer = HSteamNetConnection.Invalid;
        if (_listenP2P != HSteamListenSocket.Invalid) SteamNetworkingSockets.CloseListenSocket(_listenP2P);
        if (_listenIp != HSteamListenSocket.Invalid) SteamNetworkingSockets.CloseListenSocket(_listenIp);
        _listenP2P = _listenIp = HSteamListenSocket.Invalid;
        if (_poll != HSteamNetPollGroup.Invalid) SteamNetworkingSockets.DestroyPollGroup(_poll);
        _poll = HSteamNetPollGroup.Invalid;
        _status = ConnectionStatus.Disconnected;
        _in.Clear();
    }
}
