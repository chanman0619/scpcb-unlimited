using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Net;
using ScpcbD.Player;

namespace ScpcbD.Game;

/// <summary>
/// The menu's co-op pages (user 2026-12-20: "in the style of a lobby where one player creates a lobby and other
/// players can join it"):
///   CO-OP - your name; CREATE LOBBY; JOIN by address; the lobbies heard on the local network, click one to join.
///   LOBBY - the players (up to 4) and who's ready; the host's address for others to type; the host sets the seed
///           and difficulty and presses START once everyone's ready; the others press READY and wait. LEAVE closes it
///           (the host's lobby closes for everyone).
/// </summary>
public partial class MainMenu
{
    LineEdit _coopName = null!, _coopAddr = null!, _lobbySeed = null!, _lobbyChat = null!;
    LobbyFinder? _finder;
    const string NameFile = "user://coop/name.txt";
    bool _autoReadyDone;

    void CoopReady()
    {
        string saved = FileAccess.FileExists(NameFile) ? FileAccess.GetFileAsString(NameFile).Trim() : "";
        if (CoopNet.MyName == "") CoopNet.MyName = saved != "" ? saved : "Player";
        _coopName = MakeEdit(CoopNet.MyName, 15);
        _coopAddr = MakeEdit("127.0.0.1", 40);
        _lobbySeed = MakeEdit(RandomSeed(), 15);
        _lobbySeed.TextChanged += t => CoopNet.I?.SetSettings(t, _difficulty);
        _lobbyChat = MakeEdit("", 150);
        _lobbyChat.PlaceholderText = "type here, Enter sends";
        _lobbyChat.AddThemeFontSizeOverride("font_size", (int)(15 * S) + 4);
        _lobbyChat.TextSubmitted += t => { CoopNet.I?.SendChat(t); _lobbyChat.Text = ""; _lobbyChat.ReleaseFocus(); };
        // already in a lobby (--lobby, or back from a game the network outlived) or a co-op error to show
        if (CoopNet.Active) _tab = 7;
        else if (CoopNet.LastError != "" && GameSettings.BackToMenu) _tab = 6;
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--lobbyseed=")) is { } ls) _lobbySeed.Text = ls[12..];
        if (CmdArgs.All.Contains("--lobbyintro")) GameSettings.CoopIntro = true;
        if (CoopNet.IsHost) CoopNet.I!.SetSettings(_lobbySeed.Text, _difficulty);
    }

    void SaveName()
    {
        CoopNet.MyName = _coopName.Text.Trim() == "" ? "Player" : _coopName.Text.Trim();
        DirAccess.MakeDirRecursiveAbsolute("user://coop");
        using var f = FileAccess.Open(NameFile, FileAccess.ModeFlags.Write);
        f?.StoreString(CoopNet.MyName);
    }

    static readonly Color Grey = new(0.6f, 0.6f, 0.6f), Red = new(1f, 0.35f, 0.3f), Green = new(0.4f, 1f, 0.4f);

    void CoopTab(float x, float y, float w)
    {
        // Steam only (user 2026-12-20): players connect through Valve's relay and never see each other's IP address.
        // Direct IP / LAN play is still there for the automated tests (--host / --join), but not on this page.
        float h = 470 * S;
        Text(new Vector2(x + 20 * S, y + 8 * S), "Your name:");
        Place(_coopName, new Rect2(x + 190 * S, y + 3 * S, 220 * S, 30 * S));
        SteamPanel(new Rect2(x, y + 48 * S, w, h - 48 * S));
        string status = CoopNet.LastError != "" ? CoopNet.LastError : "";
        if (status != "") Text(new Vector2(x + 20 * S, y + h + 12 * S), Fit(status, 48), false, false, Red);
        if (CoopNet.Active) _tab = 7;   // a Steam lobby joined (from the list, or an invite)
    }

    // ---------------------------------------------------------------- Steam (test app 480 for now)

    bool _steamTried;

    /// <summary>The CO-OP page's Steam side: host through Steam (friends only or public), find lobbies, join one.</summary>
    void SteamPanel(Rect2 r)
    {
        // Steam starts with this page (single player never touches it)
        if (!_steamTried) { _steamTried = true; ScpcbD.Net.SteamNet.Ensure(GetTree()); if (ScpcbD.Net.SteamNet.Ready && CmdArgs.All.Contains("--steamfind")) ScpcbD.Net.SteamNet.I!.Search(); }
        Frame(r);
        float x = r.Position.X, y = r.Position.Y, w = r.Size.X;
        Text(new Vector2(x + 20 * S, y + 20 * S), "Steam:");
        var sn = ScpcbD.Net.SteamNet.I;
        if (!ScpcbD.Net.SteamNet.Ready || sn == null)
        {
            Text(new Vector2(x + 20 * S, y + 60 * S), Fit(ScpcbD.Net.SteamNet.InitError == "" ? "starting..." : ScpcbD.Net.SteamNet.InitError, 34), false, false, Grey, 16);
            Text(new Vector2(x + 20 * S, y + 86 * S), "Start Steam, then come back to this page.", false, false, Grey, 15);
            if (ScpcbD.Net.SteamNet.InitError != "" && Button(new Rect2(x + 20 * S, y + 120 * S, w - 40 * S, 38 * S), "TRY AGAIN", false)) { _steamTried = false; ScpcbD.Net.SteamNet.Retry(); }
            return;
        }
        Text(new Vector2(x + 110 * S, y + 20 * S), Fit(ScpcbD.Net.SteamNet.MyName, 20), false, false, Green);
        if (Button(new Rect2(x + 20 * S, y + 58 * S, w - 40 * S, 40 * S), "HOST ON STEAM (FRIENDS)", false)) HostOnSteam(false);
        if (Button(new Rect2(x + 20 * S, y + 104 * S, w - 40 * S, 40 * S), "HOST ON STEAM (PUBLIC)", false)) HostOnSteam(true);
        if (Button(new Rect2(x + 20 * S, y + 160 * S, w - 40 * S, 40 * S), sn.Searching ? "SEARCHING..." : "FIND STEAM LOBBIES", false) && !sn.Searching) sn.Search();
        float ry = y + 212 * S;
        foreach (var l in sn.Lobbies.Take(4))
        {
            string label = $"{Fit(l.Name == "" ? l.Host + "'s game" : l.Name, 20)}  {l.Players}/{CoopNet.MaxPlayers}{(l.Started ? " in game" : "")}{(l.Friend ? " *" : "")}";
            if (Button(new Rect2(x + 20 * S, ry, w - 40 * S, 36 * S), label, false, 16)) { SaveName(); CoopNet.LastError = ""; sn.Join(l.Lobby); }
            ry += 42 * S;
        }
        Text(new Vector2(x + 20 * S, r.End.Y - 58 * S), Fit(sn.Status, 38), false, false, Grey, 15);
        Text(new Vector2(x + 20 * S, r.End.Y - 34 * S), "(* a friend's)  test app 480: shows as Spacewar", false, false, Grey, 13);
    }

    void HostOnSteam(bool isPublic)
    {
        SaveName(); CoopNet.LastError = "";
        if (CoopNet.HostSteam(GetTree(), CoopNet.MyName + "'s lobby", isPublic) != null) _tab = 7;
    }

    /// <summary>The host's lobby, through Steam: invite friends (Steam's own window when the overlay's up, else this list).</summary>
    void SteamInvitePanel(Rect2 r)
    {
        var sn = ScpcbD.Net.SteamNet.I;
        if (sn == null || !ScpcbD.Net.SteamNet.Ready) return;
        Frame(r);
        float x = r.Position.X, y = r.Position.Y, w = r.Size.X;
        Text(new Vector2(x + 20 * S, y + 20 * S), "Invite friends:");
        if (Button(new Rect2(x + 20 * S, y + 52 * S, w - 40 * S, 36 * S), "STEAM INVITE WINDOW", false) && !sn.InviteOverlay())
            sn.Status = "The Steam overlay isn't up in this game: use the list below.";
        if (_invitedLobby != ScpcbD.Net.SteamNet.LobbyId) { _invited.Clear(); _invitedLobby = ScpcbD.Net.SteamNet.LobbyId; }   // a new lobby: nobody invited to it yet
        _friends ??= sn.OnlineFriends();
        if (_friendsAge++ > 300) { _friends = sn.OnlineFriends(); _friendsAge = 0; }
        float ry = y + 100 * S;
        if (_friends.Count == 0) Text(new Vector2(x + 20 * S, ry + 6 * S), "No friends online.", false, false, Grey, 16);
        foreach (var (id, name, playing) in _friends.Take(7))
        {
            Text(new Vector2(x + 20 * S, ry + 8 * S), Fit(name, 16) + (playing ? " *" : ""), false, false, playing ? Green : null, 16);
            bool sent = _invited.TryGetValue(id, out var at) && Time.GetTicksMsec() - at < 5000;   // SENT a moment, then again
            if (Button(new Rect2(x + w - 130 * S, ry, 110 * S, 32 * S), sent ? "SENT" : "INVITE", false, 15) && !sent) { sn.Invite(id); _invited[id] = Time.GetTicksMsec(); }
            ry += 38 * S;
        }
        Text(new Vector2(x + 20 * S, r.End.Y - 30 * S), Fit(sn.Status, 38), false, false, Grey, 14);
    }
    List<(ulong id, string name, bool inGame)>? _friends;
    int _friendsAge;
    // who was invited when (v0.18.1: was once per session, so a second lobby, or a lost invite, couldn't be sent again)
    readonly Dictionary<ulong, ulong> _invited = new();
    ulong _invitedLobby;

    void Join(string address)
    {
        SaveName(); CoopNet.LastError = "";
        CoopNet.JoinLobby(GetTree(), address);
        _tab = 7;
    }

    static string Fit(string s, int n) => s.Length <= n ? s : s[..(n - 3)] + "...";

    void LobbyTab(float x, float y, float w)
    {
        var net = CoopNet.I;
        if (net == null) { _tab = 6; return; }   // closed (refused, host gone, couldn't connect): the reason shows there
        bool host = CoopNet.IsHost;
        var me = net.Me;
        float h = 470 * S;
        Frame(new Rect2(x, y, w, h));
        if (!host && me == null)
        {
            Text(new Vector2(x + 20 * S, y + 20 * S), Fit(net.Status, 48));
            Text(new Vector2(x + 20 * S, y + 60 * S), "Press LEAVE to give up.", false, false, Grey);
            return;
        }
        Text(new Vector2(x + 20 * S, y + 18 * S), Fit(net.LobbyName, 40));
        // the players
        for (int i = 0; i < CoopNet.MaxPlayers; i++)
        {
            var m = net.Members.FirstOrDefault(v => v.Slot == i);
            float ry = y + (60 + 34 * i) * S;
            if (m == null) { Text(new Vector2(x + 30 * S, ry), $"{i + 1}.  -", false, false, Grey); continue; }
            Text(new Vector2(x + 30 * S, ry), $"{i + 1}.  {m.Name}{(m.Peer == 1 ? " (host)" : "")}{(m == me ? "  <you>" : "")}");
            string st = m.InGame ? "IN GAME" : m.Ready ? "READY" : "not ready";
            Text(new Vector2(x + 430 * S, ry), st, false, false, m.Ready || m.InGame ? Green : Grey);
        }
        float cy = y + 205 * S;
        string[] diffNames = { "Safe", "Euclid", "Keter", "Chaos" };
        Color[] diffCols = { new(0, 1, 0), new(1, 1, 0), new(1, 0, 0), new(0.75f, 0.2f, 1f) };
        if (host)
        {
            Text(new Vector2(x + 20 * S, cy), "Map seed:");
            Place(_lobbySeed, new Rect2(x + 160 * S, cy - 5 * S, 190 * S, 30 * S));
            if (Button(new Rect2(x + 360 * S, cy - 8 * S, 130 * S, 36 * S), "RANDOM", false)) { _lobbySeed.Text = RandomSeed(); net.SetSettings(_lobbySeed.Text, _difficulty); }
            Text(new Vector2(x + 20 * S, cy + 42 * S), "Difficulty:");
            for (int i = 0; i < 4; i++)
            {
                float dx = x + (185 + 140 * (i % 2)) * S, dy = cy + (44 + 30 * (i / 2)) * S;
                if (Tick(new Vector2(dx, dy), _difficulty == i)) { _difficulty = i; net.SetSettings(_lobbySeed.Text, _difficulty); }
                Text(new Vector2(dx + 30 * S, dy - 2 * S), diffNames[i], false, false, diffCols[i]);
            }
            if (!net.ViaSteam) {   // direct play (tests only): the address to give out, and UPnP
            var ips = IP.GetLocalAddresses().Where(a => a.Contains('.') && !a.StartsWith("127.") && !a.StartsWith("169.254.")).Take(2).ToArray();
            Text(new Vector2(x + 20 * S, cy + 116 * S), "Others join at: " + (ips.Length > 0 ? string.Join("  ", ips) : "this PC's address") + (net.Port != CoopNet.DefaultPort ? $" port {net.Port}" : ""), false, false, Grey, 16);
            // internet play: the router asked to open the port (only on the press: it changes the router)
            if (net.InternetStatus == "" && !net.InternetBusy)
            {
                if (Button(new Rect2(x + 20 * S, cy + 142 * S, 250 * S, 34 * S), "OPEN TO INTERNET", false)) net.OpenToInternet();
                Text(new Vector2(x + 285 * S, cy + 150 * S), "(asks your router, UPnP)", false, false, Grey, 15);
            }
            else
            {
                // two lines: what happened, then what to do (each sentence on its own)
                var col = net.InternetAddress != "" && net.InternetStatus.StartsWith("Open") ? Green : Grey;
                int cut = net.InternetStatus.IndexOf(". ");
                string l1 = "Internet: " + (cut > 0 ? net.InternetStatus[..(cut + 1)] : net.InternetStatus), l2 = cut > 0 ? net.InternetStatus[(cut + 2)..] : "";
                Text(new Vector2(x + 20 * S, cy + 146 * S), Fit(l1, 44), false, false, col, 15);
                if (l2 != "") Text(new Vector2(x + 20 * S, cy + 168 * S), Fit(l2, 44), false, false, col, 15);
            }
            }
            if (CmdArgs.All.Contains("--netupnpcheck") && net.InternetStatus == "" && !net.InternetBusy) net.OpenToInternet(map: false);   // test: discovery only
            var waiting = net.Members.Where(m => !m.Ready).Select(m => m.Name).ToList();
            bool can = waiting.Count == 0 && !net.Started;
            Text(new Vector2(x + 20 * S, y + h - 50 * S), net.Started ? "starting..." : can ? (net.Members.Count == 1 ? "Ready (others can join later)." : "Everyone's ready.") : "Waiting for: " + Fit(string.Join(", ", waiting), 30), false, false, can ? Green : Grey);
            var autostart = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--autostart="));
            bool auto = autostart != null && int.TryParse(autostart[12..], out var need) && net.Members.Count >= need && can;
            if ((Button(new Rect2(x + w - 180 * S, y + h + 20 * S, 180 * S, 70 * S), "START", false) && can) || auto) { StartCoop(net); return; }   // (the scene changes here: nothing more to draw)
            if (!net.Started) CharacterButton(x, y + h + 20 * S);
            // the population (user 2026-12-20: spawned once, by the host's lobby settings; the players get the host's people)
            if (!net.Started) CoopSavePicker(net, new Rect2(x + w + 20 * S, y + 290 * S, 360 * S, 175 * S));
            if (net.ViaSteam) SteamInvitePanel(new Rect2(x + w + 400 * S, y, 340 * S, 425 * S));
            LobbyChat(new Rect2(x + w + (net.ViaSteam ? 760 : 400) * S, y, 340 * S, 425 * S));
            if (!net.Started && ContinueSave == null)
            {
                var ar = new Rect2(x + w + 20 * S, y, 360 * S, 270 * S);
                Frame(ar);
                Text(new Vector2(ar.Position.X + 20 * S, ar.Position.Y + 20 * S), "Population:");
                GameSettings.PopClassD = Stepper(new Vector2(ar.Position.X + 20 * S, ar.Position.Y + 65 * S), "Class-D", GameSettings.PopClassD);
                GameSettings.PopGuards = Stepper(new Vector2(ar.Position.X + 20 * S, ar.Position.Y + 105 * S), "Guards", GameSettings.PopGuards);
                GameSettings.PopScientists = Stepper(new Vector2(ar.Position.X + 20 * S, ar.Position.Y + 145 * S), "Researchers", GameSettings.PopScientists);
                // the intro (user 2026-12-21): everyone wakes in a cell of their own and follows the escort
                GameSettings.CoopIntro = Tick(new Vector2(ar.Position.X + 20 * S, ar.Position.Y + 186 * S), GameSettings.CoopIntro);
                Text(new Vector2(ar.Position.X + 50 * S, ar.Position.Y + 184 * S), "Start with the intro", false, false, null, 16, ar.Size.X - 60 * S);
                if (Button(new Rect2(ar.Position.X + 20 * S, ar.Position.Y + 222 * S, 140 * S, 34 * S), "DEFAULTS", false))
                { GameSettings.PopClassD = 8; GameSettings.PopGuards = 6; GameSettings.PopScientists = 8; }
                Text(new Vector2(ar.Position.X + 190 * S, ar.Position.Y + 230 * S), $"{GameSettings.PopClassD + GameSettings.PopGuards + GameSettings.PopScientists} people", false, false, Grey);
                net.SetSettings(_lobbySeed.Text, _difficulty);
            }
        }
        else
        {
            Text(new Vector2(x + 20 * S, cy), "Map seed:  " + (net.Seed == "" ? "(random)" : net.Seed));
            int d = Mathf.Clamp(net.Difficulty, 0, 3);
            Text(new Vector2(x + 20 * S, cy + 42 * S), "Difficulty:");
            Text(new Vector2(x + 185 * S, cy + 42 * S), diffNames[d], false, false, diffCols[d]);
            Text(new Vector2(x + 20 * S, cy + 84 * S), "Population:");
            Text(new Vector2(x + 20 * S, cy + 114 * S), $"{net.PopClassD} Class-D, {net.PopGuards} guards, {net.PopScientists} researchers", false, false, null, 16, w - 40 * S);   // its own line, kept inside the panel
            Text(new Vector2(x + 20 * S, cy + 146 * S), net.Intro ? "Starts with the intro: a cell each, then the escort." : "No intro: everyone starts in SCP-173's chamber.", false, false, Grey, 16, w - 40 * S);
            Text(new Vector2(x + 20 * S, y + h - 50 * S), net.Started ? "The host is loading the game..." : me!.Ready ? "Waiting for the host to start." : "Press READY when you are.", false, false, net.Started ? Green : Grey);
            if (!net.Started && Button(new Rect2(x + w - 180 * S, y + h + 20 * S, 180 * S, 70 * S), me!.Ready ? "NOT READY" : "READY", false)) net.SetReady(!me.Ready);
            if (!net.Started) CharacterButton(x, y + h + 20 * S);
            if (!_autoReadyDone && CmdArgs.All.Contains("--autoready") && !me!.Ready) { _autoReadyDone = true; net.SetReady(true); }
            LobbyChat(new Rect2(x + w + 20 * S, y, 420 * S, 425 * S));
        }
    }

    // ---------------------------------------------------------------- the CHARACTER customizer (co-op only)
    // user 2026-12-21: "put in a character customizer for coop only that lets them change their gender, skin tone, dclass
    // uniform colour". What the others see of this player (PlayerAvatar): kept in settings.cfg and sent to the lobby.

    bool _lookOpen = CmdArgs.All.Contains("--menulook");
    bool _lookGear;
    CoopLook _look, _lookWas;
    LookPreview? _lookPrev;

    void CharacterButton(float x, float y)
    {
        if (!Button(new Rect2(x, y, 220 * S, 70 * S), "CHARACTER", false)) return;
        OpenLook();
    }

    void OpenLook()
    {
        _look = _lookWas = CoopLook.Parse(CoopNet.MyLook);
        _lookOpen = true;
    }

    /// <summary>A row of colour swatches, the picked one framed in white; returns the pick.</summary>
    int Swatches(Vector2 p, Color[] cols, int on)
    {
        float sz = 34 * S, gap = 8 * S;
        for (int i = 0; i < cols.Length; i++)
        {
            var r = new Rect2(p + new Vector2(i * (sz + gap), 0), new Vector2(sz, sz));
            Gamepad.Target(r);
            if (i == on) DrawRect(r.Grow(4 * S), Colors.White);
            else if (r.HasPoint(_mouse)) DrawRect(r.Grow(2 * S), new Color(0.5f, 0.5f, 0.5f));
            DrawRect(r, cols[i]);
            if (r.HasPoint(_mouse) && _clicked) { _clicked = false; ScpcbD.World.Sfx.Play2D(this, @"SFX\Interact\Button.ogg"); on = i; }
        }
        return on;
    }

    void CharacterTab(float x, float y, float w)
    {
        if (!_lookInit) { _lookInit = true; _look = _lookWas = CoopLook.Parse(CoopNet.MyLook); }
        float h = 470 * S;
        var r = new Rect2(x, y, w + 360 * S, h);
        Frame(r);
        // the body, turning, in its own little world
        if (_lookPrev == null || !IsInstanceValid(_lookPrev)) _lookPrev = LookPreview.Make(this);
        _lookPrev.Gear = _lookGear ? GearBits.GasMask | GearBits.Bandolier | GearBits.MedBag | GearBits.Gun : GearBits.None;
        _lookPrev.Show(_look, CoopNet.I?.Me?.Name ?? CoopNet.MyName);
        var pr = new Rect2(x + 10 * S, y + 10 * S, (h - 20 * S) * 360 / 520f, h - 20 * S);
        DrawRect(pr, new Color(0.07f, 0.07f, 0.075f));
        DrawTextureRect(_lookPrev.GetTexture(), pr, false);

        float cx = pr.End.X + 30 * S, cy = y + 20 * S, cw = r.End.X - cx - 20 * S;
        Text(new Vector2(cx, cy), "CHARACTER", false, false, null, 0, cw);
        Text(new Vector2(cx, cy + 34 * S), "How the other players see you.", false, false, Grey, 16, cw);

        cy += 80 * S;
        Text(new Vector2(cx, cy), "Body:", false, false, null, 18);
        bool male = Tick(new Vector2(cx + 120 * S, cy + 2 * S), !_look.Female);
        Text(new Vector2(cx + 150 * S, cy), "Male", false, false, null, 18);
        bool fem = Tick(new Vector2(cx + 250 * S, cy + 2 * S), _look.Female);
        Text(new Vector2(cx + 280 * S, cy), "Female", false, false, null, 18);
        if (male && _look.Female) _look = _look with { Female = false };
        else if (fem && !_look.Female) _look = _look with { Female = true };

        cy += 50 * S;
        Text(new Vector2(cx, cy), "Face:", false, false, null, 18);
        if (_look.Female) Text(new Vector2(cx + 120 * S, cy), "-", false, false, Grey, 18);
        else
        {
            if (Button(new Rect2(cx + 120 * S, cy - 4 * S, 34 * S, 30 * S), "<", false)) _look = _look with { Face = (_look.Face + CoopLook.Faces.Length - 1) % CoopLook.Faces.Length };
            Text(new Vector2(cx + 245 * S, cy + 11 * S), CoopLook.Faces[_look.Face], false, true, null, 18);
            if (Button(new Rect2(cx + 336 * S, cy - 4 * S, 34 * S, 30 * S), ">", false)) _look = _look with { Face = (_look.Face + 1) % CoopLook.Faces.Length };
        }

        cy += 54 * S;
        Text(new Vector2(cx, cy), "Skin tone:  " + CoopLook.Skins[_look.Skin].name, false, false, null, 18);
        _look = _look with { Skin = Swatches(new Vector2(cx, cy + 32 * S), System.Array.ConvertAll(CoopLook.Skins, s => s.c), _look.Skin) };

        cy += 90 * S;
        Text(new Vector2(cx, cy), "Uniform:  " + CoopLook.Uniforms[_look.Uniform].name, false, false, null, 18);
        _look = _look with { Uniform = Swatches(new Vector2(cx, cy + 32 * S), System.Array.ConvertAll(CoopLook.Uniforms, s => s.c), _look.Uniform) };

        cy += 90 * S;
        _lookGear = Tick(new Vector2(cx, cy + 2 * S), _lookGear);
        Text(new Vector2(cx + 30 * S, cy), "Try on some gear (preview only)", false, false, Grey, 16, cw);

        float by = y + h + 20 * S;
        if (Button(new Rect2(x, by, 220 * S, 70 * S), "CANCEL", false)) { _look = _lookWas; _lookOpen = false; _lookInit = false; }
        if (Button(new Rect2(r.End.X - 220 * S, by, 220 * S, 70 * S), "DONE", false))
        {
            GameSettings.CoopLook = _look.ToString();
            GameSettings.Save();
            CoopNet.I?.SetLook(GameSettings.CoopLook);
            GD.Print($"[lobby] look saved: {GameSettings.CoopLook}");
            _lookOpen = false; _lookInit = false;
        }
    }
    bool _lookInit;

    /// <summary>The lobby's chat and voice (user 2026-12-20: "add both voice and global chat to the coop lobby"): the same
    /// conversation the game's chat carries on; voice as in the game (push to talk or always on), heard plainly here.</summary>
    void LobbyChat(Rect2 r)
    {
        // keep it on the screen (a narrow window): never past the right edge
        float right = GetViewportRect().Size.X - 12 * S;
        if (r.End.X > right) r = new Rect2(r.Position.X, r.Position.Y, Mathf.Max(200 * S, right - r.Position.X), r.Size.Y);
        Frame(r);
        float x = r.Position.X, y = r.Position.Y, w = r.Size.X;
        Text(new Vector2(x + 20 * S, y + 16 * S), "Chat:");
        string vs = GameSettings.VoiceAlwaysOn ? "voice: always on" : "voice: hold " + KeyBinds.Name(KeyBinds.Get("voice"));
        Text(new Vector2(x + 110 * S, y + 20 * S), vs, false, false, Grey, 14);
        // who's talking
        float ty = y + 48 * S;
        foreach (var (slot, label) in ScpcbD.Game.CoopComms.Talkers())
        {
            Text(new Vector2(x + 20 * S, ty), Fit(label, 30), false, false, ScpcbD.Game.CoopComms.SlotColors[Mathf.Clamp(slot, 0, 3)], 14);
            ty += 20 * S;
        }
        var lines = new Rect2(x + 6 * S, ty + 4 * S, w - 12 * S, r.End.Y - 52 * S - ty - 4 * S);
        if (_font != null) ScpcbD.Game.CoopComms.DrawLines(this, _font, lines, (int)(14 * S) + 4, 22 * S, _ => 1f);
        if (CoopNet.ChatLog.Count == 0) Text(new Vector2(x + 20 * S, lines.End.Y - 30 * S), "Nothing said yet.", false, false, Grey, 15);
        Place(_lobbyChat, new Rect2(x + 12 * S, r.End.Y - 44 * S, w - 24 * S, 32 * S));
        _lobbyChatShown = true;
        LobbyChatTest();
    }
    bool _lobbyChatShown;

    // --netlobbychat: a line typed and sent through the lobby's own box (as a player would)
    bool _lobbyTyped;
    void LobbyChatTest()
    {
        if (_lobbyTyped || !CmdArgs.All.Contains("--netlobbychat") || CoopNet.I is not { } n || n.Members.Count < 2) return;
        _lobbyTyped = true;
        _lobbyChat.Text = $"typed in the lobby by {CoopNet.MyName}";
        _lobbyChat.EmitSignal(LineEdit.SignalName.TextSubmitted, _lobbyChat.Text);
    }

    // continuing a co-op save (the host): -1 = a new game
    List<(string path, SaveData data)>? _coopSaves;
    int _coopSaveIx = -1;
    (string path, SaveData data)? ContinueSave => _coopSaves != null && _coopSaveIx >= 0 && _coopSaveIx < _coopSaves.Count ? _coopSaves[_coopSaveIx] : null;

    /// <summary>The host's "Game:" box: a new game or one of the co-op saves (its seed and difficulty go with it).</summary>
    void CoopSavePicker(CoopNet net, Rect2 ar)
    {
        if (_coopSaves == null)
        {
            _coopSaves = SaveData.List().Where(s => s.data.IsCoop && !s.data.Cleared).OrderByDescending(s => s.data.Date).ToList();
            if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--lobbycontinue=")) is { } lc) { _coopSaveIx = _coopSaves.FindIndex(s => s.data.Name == lc[16..]); GD.Print($"[net] lobbycontinue {lc[16..]}: {_coopSaves.Count} co-op saves, picked #{_coopSaveIx}"); }
        }
        Frame(ar);
        Text(new Vector2(ar.Position.X + 20 * S, ar.Position.Y + 20 * S), "Game:");
        var cs = ContinueSave;
        string label = cs is { } c ? Fit(c.data.Name, 22) : "NEW GAME";
        Text(new Vector2(ar.Position.X + 100 * S, ar.Position.Y + 20 * S), label, false, false, cs != null ? Green : null);
        if (_coopSaves.Count > 0)
        {
            if (Button(new Rect2(ar.Position.X + 20 * S, ar.Position.Y + 60 * S, 150 * S, 34 * S), "< PREVIOUS", false)) _coopSaveIx = _coopSaveIx <= -1 ? _coopSaves.Count - 1 : _coopSaveIx - 1;
            if (Button(new Rect2(ar.Position.X + 190 * S, ar.Position.Y + 60 * S, 150 * S, 34 * S), "NEXT >", false)) _coopSaveIx = _coopSaveIx >= _coopSaves.Count - 1 ? -1 : _coopSaveIx + 1;
        }
        else Text(new Vector2(ar.Position.X + 20 * S, ar.Position.Y + 66 * S), "No co-op saves yet.", false, false, Grey, 16);
        if (ContinueSave is { } now)
        {
            var d = now.data;
            Text(new Vector2(ar.Position.X + 20 * S, ar.Position.Y + 110 * S), $"{(d.Date.Length >= 16 ? d.Date[..16] : d.Date)}  {SaveData.FormatPlayTime(d.PlayTime)}", false, false, Grey, 15);
            Text(new Vector2(ar.Position.X + 20 * S, ar.Position.Y + 136 * S), Fit("Players: " + (d.Coop.Count == 0 ? "host only" : string.Join(", ", d.Coop.Select(p => p.Name))), 36), false, false, Grey, 15);
            // its seed and difficulty are the lobby's
            if (_lobbySeed.Text != d.Seed || _difficulty != d.Difficulty) { _lobbySeed.Text = d.Seed; _difficulty = d.Difficulty; net.SetSettings(d.Seed, d.Difficulty); }
        }
    }

    void StartCoop(CoopNet net)
    {
        net.SetSettings(_lobbySeed.Text, _difficulty);
        // a blank seed is picked here, not while loading: the others build the same map at the same time
        string seed = _lobbySeed.Text != "" ? _lobbySeed.Text : RandomSeed();
        net.StartGame(ContinueSave is { } cs ? GameRoot.CoopHeader(cs.path) : GameRoot.CoopHeader(seed, _difficulty, net.Intro));
        GameSettings.LaunchName = "coop";
        GameSettings.LaunchSeed = seed;
        GameSettings.LaunchDifficulty = _difficulty;
        GameSettings.Launch = true;
        GameSettings.LaunchLoad = ContinueSave?.path ?? "";   // continuing a co-op save: the world from it
        if (ContinueSave is { } cont) GD.Print($"[net] starting from the co-op save {cont.path}");
        GameRoot.LastSeed = null;
        GameSettings.Save();
        _finder?.Close(); _finder = null;
        GetTree().ReloadCurrentScene();
    }

    public override void _ExitTree() => _finder?.Close();
}
