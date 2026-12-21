using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using Steamworks;

namespace ScpcbD.Net;

/// <summary>
/// Steam for co-op (user 2026-12-20: "lets test with 480 for now"): Steam lobbies to find and invite friends, and
/// Valve's relay to connect without port forwarding (see <see cref="SteamPeer"/>). It runs as Valve's public test app,
/// Spacewar (App ID 480), until the game has its own App ID - Steam shows players as "playing Spacewar", and the
/// lobby list is shared with every other 480 test, so lobbies are tagged and filtered ("game" = "scpcbu").
///
/// Started only when the CO-OP page opens (so single player never touches Steam). With Steam not running, or no
/// steam_api64.dll, <see cref="Ready"/> stays false and co-op keeps its direct (IP / LAN) connections.
/// </summary>
public partial class SteamNet : Node
{
    public const uint AppId = 480;   // Spacewar, Valve's test app: the game's own App ID goes here once it has one
    const string Tag = "scpcbu";

    public static SteamNet? I { get; private set; }
    public static bool Ready => I?._ok == true;
    public static string InitError = "";
    public static string MyName => Ready ? SteamFriends.GetPersonaName() : "";
    public static ulong MyId => Ready ? SteamUser.GetSteamID().m_SteamID : 0;
    public static bool Log => CmdArgs.All.Contains("--netlog") || CmdArgs.All.Contains("--steamlog");

    bool _ok;
    CSteamID _lobby = CSteamID.Nil;
    public static ulong LobbyId => I?._lobby.m_SteamID ?? 0;
    CallResult<LobbyCreated_t>? _created;
    CallResult<LobbyEnter_t>? _entered;
    CallResult<LobbyMatchList_t>? _listed;
    Callback<GameLobbyJoinRequested_t>? _invited;
    Callback<LobbyDataUpdate_t>? _dataUpdated;

    /// <summary>A lobby someone else hosts: what the list shows.</summary>
    public sealed class Found { public ulong Lobby, Owner; public string Name = "", Host = ""; public int Players; public bool Started, Friend; }
    public readonly List<Found> Lobbies = new();
    public bool Searching { get; private set; }
    public string Status = "";
    /// <summary>A Steam lobby was entered (ours or someone's): its owner, to connect to.</summary>
    public event Action<ulong>? Entered;
    /// <summary>An invite was accepted (in Steam's chat or friends list) while the game runs.</summary>
    public event Action<ulong>? InviteAccepted;

    /// <summary>Start Steam (once); false if it isn't there.</summary>
    public static bool Ensure(SceneTree tree)
    {
        if (I != null) return I._ok;
        var n = new SteamNet { Name = "SteamNet", ProcessMode = ProcessModeEnum.Always };
        I = n;
        try
        {
            // the App ID without a steam_appid.txt beside the game: Steam reads these when the API starts
            System.Environment.SetEnvironmentVariable("SteamAppId", AppId.ToString());
            System.Environment.SetEnvironmentVariable("SteamGameId", AppId.ToString());
            if (!Packsize.Test() || !DllCheck.Test()) InitError = "the Steam library doesn't match this build";
            else if (!SteamAPI.Init()) InitError = "Steam isn't running (or isn't signed in)";
            else n._ok = true;
        }
        catch (DllNotFoundException) { InitError = "steam_api64.dll is missing"; }
        catch (Exception ex) { InitError = ex.Message; }
        tree.Root.CallDeferred(Node.MethodName.AddChild, n);
        if (n._ok)
        {
            SteamNetworkingUtils.InitRelayNetworkAccess();   // warm the relay up now, so connecting is quick later
            n._invited = Callback<GameLobbyJoinRequested_t>.Create(r =>
            {
                GD.Print($"[steam] invite accepted: lobby {r.m_steamIDLobby}");
                n.InviteAccepted?.Invoke(r.m_steamIDLobby.m_SteamID);
                if (CoopNet.Active) { n.Status = "Leave this game or lobby first, then accept the invite again."; return; }
                n.Join(r.m_steamIDLobby.m_SteamID);
            });
            n._dataUpdated = Callback<LobbyDataUpdate_t>.Create(_ => n.RefreshFound());
            GD.Print($"[steam] ready: {SteamFriends.GetPersonaName()} ({SteamUser.GetSteamID().m_SteamID}), app {SteamUtils.GetAppID()}");
        }
        else GD.Print("[steam] not available: " + InitError);
        return n._ok;
    }

    /// <summary>Steam wasn't there before: try again (e.g. after starting it).</summary>
    public static void Retry()
    {
        if (I == null || I._ok) return;
        var old = I; I = null;
        old.QueueFree();
    }

    public override void _Process(double delta) { if (_ok) SteamAPI.RunCallbacks(); }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest || what == NotificationPredelete) Shutdown();
    }

    void Shutdown()
    {
        if (!_ok) return;
        LeaveLobby();
        _ok = false;
        SteamAPI.Shutdown();
    }

    // ---------------------------------------------------------------- hosting

    /// <summary>The host's Steam lobby (friends-only, or public in the lobby list too); Entered fires with our own id.</summary>
    public void CreateLobby(string name, bool isPublic)
    {
        if (!_ok) return;
        LeaveLobby();
        Status = "making the Steam lobby...";
        _created = CallResult<LobbyCreated_t>.Create((r, fail) =>
        {
            if (fail || r.m_eResult != EResult.k_EResultOK) { Status = $"Steam wouldn't make the lobby ({r.m_eResult})"; GD.PrintErr("[steam] " + Status); return; }
            _lobby = new CSteamID(r.m_ulSteamIDLobby);
            SteamMatchmaking.SetLobbyData(_lobby, "game", Tag);
            SteamMatchmaking.SetLobbyData(_lobby, "proto", CoopNet.Proto);
            SteamMatchmaking.SetLobbyData(_lobby, "name", name);
            SteamMatchmaking.SetLobbyData(_lobby, "host", SteamFriends.GetPersonaName());
            SteamMatchmaking.SetLobbyData(_lobby, "players", "1");
            Status = isPublic ? "Steam lobby: public" : "Steam lobby: friends only";
            GD.Print($"[steam] lobby {_lobby.m_SteamID} made ({(isPublic ? "public" : "friends only")})");
            Entered?.Invoke(MyId);
        });
        _created.Set(SteamMatchmaking.CreateLobby(isPublic ? ELobbyType.k_ELobbyTypePublic : ELobbyType.k_ELobbyTypeFriendsOnly, CoopNet.MaxPlayers));
    }

    /// <summary>The host: what the lobby list shows about us.</summary>
    public void UpdateLobby(int players, bool started)
    {
        if (!_ok || _lobby == CSteamID.Nil || SteamMatchmaking.GetLobbyOwner(_lobby) != SteamUser.GetSteamID()) return;
        SteamMatchmaking.SetLobbyData(_lobby, "players", players.ToString());
        SteamMatchmaking.SetLobbyData(_lobby, "started", started ? "1" : "0");
        SteamMatchmaking.SetLobbyJoinable(_lobby, players < CoopNet.MaxPlayers);
    }

    /// <summary>Steam's invite window (the overlay), or false if the overlay isn't up.</summary>
    public bool InviteOverlay()
    {
        if (!_ok || _lobby == CSteamID.Nil || !SteamUtils.IsOverlayEnabled()) return false;
        SteamFriends.ActivateGameOverlayInviteDialog(_lobby);
        return true;
    }

    /// <summary>Friends online now: for the lobby's own invite list (works without the overlay).</summary>
    public List<(ulong id, string name, bool inGame)> OnlineFriends()
    {
        var list = new List<(ulong, string, bool)>();
        if (!_ok) return list;
        int n = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
        for (int i = 0; i < n; i++)
        {
            var f = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
            if (SteamFriends.GetFriendPersonaState(f) == EPersonaState.k_EPersonaStateOffline) continue;
            bool playing = SteamFriends.GetFriendGamePlayed(f, out var gi) && gi.m_gameID.AppID().m_AppId == AppId;
            list.Add((f.m_SteamID, SteamFriends.GetFriendPersonaName(f), playing));
        }
        list.Sort((a, b) => a.Item3 != b.Item3 ? (a.Item3 ? -1 : 1) : string.Compare(a.Item2, b.Item2, StringComparison.OrdinalIgnoreCase));
        return list;
    }

    public void Invite(ulong friend)
    {
        if (!_ok || _lobby == CSteamID.Nil) return;
        bool ok = SteamMatchmaking.InviteUserToLobby(_lobby, new CSteamID(friend));
        GD.Print($"[steam] invite to {SteamFriends.GetFriendPersonaName(new CSteamID(friend))}: {(ok ? "sent" : "failed")}");
    }

    // ---------------------------------------------------------------- finding and joining

    /// <summary>Public lobbies of this game, and any lobby a friend is in.</summary>
    public void Search()
    {
        if (!_ok || Searching) return;
        Searching = true; Status = "searching Steam...";
        Lobbies.Clear();
        // friends' lobbies (friends-only lobbies aren't in the public list)
        int n = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
        for (int i = 0; i < n; i++)
        {
            var f = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
            if (SteamFriends.GetFriendGamePlayed(f, out var gi) && gi.m_gameID.AppID().m_AppId == AppId && gi.m_steamIDLobby.IsValid())
            {
                SteamMatchmaking.RequestLobbyData(gi.m_steamIDLobby);
                Lobbies.Add(new Found { Lobby = gi.m_steamIDLobby.m_SteamID, Friend = true, Host = SteamFriends.GetFriendPersonaName(f) });
            }
        }
        SteamMatchmaking.AddRequestLobbyListStringFilter("game", Tag, ELobbyComparison.k_ELobbyComparisonEqual);
        SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
        _listed = CallResult<LobbyMatchList_t>.Create((r, fail) =>
        {
            Searching = false;
            if (!fail)
                for (int i = 0; i < (int)r.m_nLobbiesMatching; i++)
                {
                    var id = SteamMatchmaking.GetLobbyByIndex(i);
                    if (!Lobbies.Exists(l => l.Lobby == id.m_SteamID)) Lobbies.Add(new Found { Lobby = id.m_SteamID });
                }
            RefreshFound();
            Status = Lobbies.Count == 0 ? "No Steam lobbies found." : $"{Lobbies.Count} Steam {(Lobbies.Count == 1 ? "lobby" : "lobbies")}";
            if (Log) GD.Print($"[steam] search: {Status}: " + string.Join(", ", Lobbies.ConvertAll(l => $"{l.Name} ({l.Host}, {l.Players}/4{(l.Friend ? ", friend" : "")})")));
        });
        _listed.Set(SteamMatchmaking.RequestLobbyList());
    }

    void RefreshFound()
    {
        foreach (var l in Lobbies)
        {
            var id = new CSteamID(l.Lobby);
            if (SteamMatchmaking.GetLobbyData(id, "game") is var g && g != "" && g != Tag) { l.Name = ""; continue; }   // a friend's other 480 test
            l.Name = SteamMatchmaking.GetLobbyData(id, "name");
            if (SteamMatchmaking.GetLobbyData(id, "host") is { Length: > 0 } h) l.Host = h;
            int.TryParse(SteamMatchmaking.GetLobbyData(id, "players"), out l.Players);
            l.Started = SteamMatchmaking.GetLobbyData(id, "started") == "1";
            l.Owner = SteamMatchmaking.GetLobbyOwner(id).m_SteamID;
        }
        Lobbies.RemoveAll(l => l.Name == "" && !l.Friend);
    }

    /// <summary>Into someone's Steam lobby; Entered fires with the owner (the host) to connect to.</summary>
    public void Join(ulong lobby)
    {
        if (!_ok) return;
        LeaveLobby();
        Status = "joining the Steam lobby...";
        _entered = CallResult<LobbyEnter_t>.Create((r, fail) =>
        {
            if (fail || r.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            { Status = "couldn't join that Steam lobby (full, or gone)"; GD.PrintErr("[steam] " + Status); return; }
            _lobby = new CSteamID(r.m_ulSteamIDLobby);
            var owner = SteamMatchmaking.GetLobbyOwner(_lobby);
            if (SteamMatchmaking.GetLobbyData(_lobby, "proto") is { Length: > 0 } p && p != CoopNet.Proto)
            { Status = "that lobby runs a different version of the game"; LeaveLobby(); return; }
            Status = "connecting through Steam...";
            GD.Print($"[steam] in lobby {_lobby.m_SteamID}, host {SteamFriends.GetFriendPersonaName(owner)} ({owner.m_SteamID})");
            Entered?.Invoke(owner.m_SteamID);
            if (owner == SteamUser.GetSteamID()) { Status = "That's your own lobby."; LeaveLobby(); return; }
            CoopNet.JoinSteam(GetTree(), owner.m_SteamID);   // the game's own lobby, over Steam's relay to its owner
        });
        _entered.Set(SteamMatchmaking.JoinLobby(new CSteamID(lobby)));
    }

    /// <summary>Is this Steam user in our lobby (the host lets in only them).</summary>
    public static bool IsLobbyMember(ulong who)
    {
        if (I == null || !I._ok || I._lobby == CSteamID.Nil) return false;
        int n = SteamMatchmaking.GetNumLobbyMembers(I._lobby);
        for (int i = 0; i < n; i++) if (SteamMatchmaking.GetLobbyMemberByIndex(I._lobby, i).m_SteamID == who) return true;
        return false;
    }

    public void LeaveLobby()
    {
        if (!_ok || _lobby == CSteamID.Nil) return;
        SteamMatchmaking.LeaveLobby(_lobby);
        GD.Print($"[steam] left lobby {_lobby.m_SteamID}");
        _lobby = CSteamID.Nil;
    }
}
