using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Net;
using ScpcbD.Player;
namespace ScpcbD.Game;

/// <summary>
/// Test (user 2026-12-21: does a joiner's open / read / close work for every item?). Host --netgive: each joiner is
/// given a gas mask, radio, keycard, S-NAV, first aid kit, vest, an annex document and a wallet. Joiner --netinvcycle:
/// for each in turn, used, put away, used again, and used once more while still held - logging what's held / worn /
/// on screen each time, with a screenshot of each first use (--netinvcycle=DIR).
/// </summary>
public partial class GameRoot
{
    bool _netGiven;
    static readonly (string name, string temp)[] GiveList =
    {
        ("Gas Mask", "gasmask"), ("Radio Transceiver", "radio"), ("Level 3 Key Card", "key3"), ("S-NAV 300 Navigator", "nav"),
        ("First Aid Kit", "firstaid"), ("Ballistic Vest", "vest"), ("Notebook (Yellow)", "adoc"), ("Wallet", "wallet"),
    };

    void NetGiveTick()
    {
        if (_netGiven || !CmdArgs.All.Contains("--netgive") || _frames < 300) return;
        foreach (var r in _remotes.Values)
        {
            if (r.Pc is not { Inv: { } inv } pc) continue;
            _netGiven = true;
            using (Players.FocusOn(pc))
                foreach (var (name, temp) in GiveList)
                {
                    var b = pc.GlobalPosition / Units.BlitzToMeters;
                    inv.PickItem(_facility.SpawnItem(name, temp, b.X, b.Y, -b.Z));
                }
            GD.Print($"[net] netgive: player {r.Slot} has [{string.Join(", ", inv.Slots.Where(s => s != null).Select(s => s!.Data.TempName))}]");
        }
    }

    /// <summary>Host --netgivegear[=F:PNG]: the first joiner is given a bandolier, a medical bag and a P90 (held) and wears a
    /// gas mask; the host wears a hazmat suit and carries a bandolier. At frame 420 the joiner is stood 1.6 m in front of
    /// the host, facing them (their own screen sees the host: joiner --netshot-at); at F the host's screen is saved.</summary>
    void NetGearTick()
    {
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netgivegear")) is not { } arg) return;
        var r = _remotes.Values.FirstOrDefault(x => x.Pc is { Inv: not null });
        if (r?.Pc is not { Inv: { } inv } pc) return;
        if (_frames == 360)
        {
            using (Players.FocusOn(pc))
                foreach (var (name, temp) in new[] { ("Bandolier", "bandolier"), ("Medical Bag", "medbag"), ("P90", "p90") })
                {
                    var b = pc.GlobalPosition / Units.BlitzToMeters;
                    var it = _facility.SpawnItem(name, temp, b.X, b.Y, -b.Z);
                    inv.PickItem(it);
                    if (temp == "p90") inv.SelectedItem = it;
                }
            pc.WearingGasMask = 1;
            _player.WearingHazmat = 1;
            var hb = _player.GlobalPosition / Units.BlitzToMeters;
            _inventory.PickItem(_facility.SpawnItem("Bandolier", "bandolier", hb.X, hb.Y, -hb.Z));
            GD.Print($"[net] netgivegear: player {r.Slot} has [{string.Join(", ", inv.Slots.Where(s => s != null).Select(s => s!.Data.TempName))}] holding {inv.SelectedItem?.Data.TempName}; the host wears a hazmat suit");
        }
        if (_frames == 420 || _frames % 120 == 0 && _frames > 420 && _frames < 1200)
        {
            var fwd = (-_player.GlobalBasis.Z with { Y = 0 }).Normalized();
            pc.Teleport(_player.GlobalPosition - new Vector3(0, 0.3f * Units.BlitzToMeters + 0.05f, 0) + fwd * 1.6f, _player.Rotation.Y + Mathf.Pi);
            _player.SetPitch(-0.1f);
        }
        if (_frames % 120 == 0) GD.Print($"[net] gear f={_frames}: host {_player.Gear}, player {r.Slot} {pc.Gear}");
        if (arg.Contains('=') && arg[(arg.IndexOf('=') + 1)..].Split(':', 2) is { Length: 2 } fs && int.TryParse(fs[0], out int f) && _frames == f)
        {
            GetViewport().GetTexture().GetImage().SavePng(fs[1]);
            GD.Print($"[net] gear shot saved: {fs[1]}");
        }
    }

    /// <summary>Joiner --netwalletcard (with host --netgive): the level 3 card goes into the wallet (the slots logged for
    /// a few frames: does it flash back?), is taken in hand from the wallet's pocket, and a level 1-3 card door is pressed
    /// with it.</summary>
    ScpcbD.World.DoorNode? _wcDoor; int _wcFrom = -1;
    void NetWalletCardTick()
    {
        if (!CmdArgs.All.Contains("--netwalletcard") || _frames < 650) return;
        var inv = _inventory;
        int key = System.Array.FindIndex(inv.Slots, s => s?.Data.TempName == "key3"), wal = System.Array.FindIndex(inv.Slots, s => s?.Data.TempName == "wallet");
        if (_frames == 650)
        {
            GD.Print($"[net] walletcard: key slot {key}, wallet slot {wal}");
            if (key < 0 || wal < 0) return;
            _wcFrom = key;
            ScpcbD.Player.Inventory.NetAct!(new PlayerAct(PlayerActKind.Combine, key, wal));
            if (inv.WillStore(inv.Slots[key]!, inv.Slots[wal]!)) inv.Slots[key] = null;
        }
        if (_frames > 650 && _frames < 680 && _wcFrom >= 0 && inv.Slots[_wcFrom] != null) GD.Print($"[net] walletcard f={_frames}: FLASH - slot {_wcFrom} holds {inv.Slots[_wcFrom]!.Data.TempName} again");
        if (_frames == 700 && wal >= 0)
        {
            var w = inv.Slots[wal]!.Data;
            int pocket = w.SecondInv == null ? -1 : System.Array.FindIndex(w.SecondInv, d => d?.TempName == "key3");
            GD.Print($"[net] walletcard: in the wallet's pocket {pocket}; slots [{string.Join(",", inv.Slots.Select(s => s?.Data.TempName ?? "-"))}]");
            ScpcbD.Player.Inventory.NetAct!(new PlayerAct(PlayerActKind.BoxSelect, wal, System.Math.Max(0, pocket)));
        }
        if (_frames == 760)
        {
            GD.Print($"[net] walletcard: holding {inv.SelectedItem?.Data.Name ?? "nothing"}");
            _wcDoor = _facility.Doors.Where(d => d.Data.KeyCard is >= 1 and <= 3 && d.Data.Code == "" && !d.Open && d.ButtonPicks[0] != null)
                .OrderBy(d => d.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
            if (_wcDoor != null)
            {
                var b0 = _wcDoor.ButtonPicks[0]!.GlobalPosition; var away = (b0 - _wcDoor.GlobalPosition) with { Y = 0 };
                _player.Teleport((b0 + away.Normalized() * 0.45f * Units.BlitzToMeters) with { Y = _wcDoor.GlobalPosition.Y + 0.05f }, 0);
                GD.Print($"[net] walletcard: door #{_facility.Doors.IndexOf(_wcDoor)} needs level {_wcDoor.Data.KeyCard}");
            }
        }
        if (_wcDoor != null && _frames > 760 && _frames < 900)
        {
            var d = _wcDoor.ButtonPicks[0]!.GlobalPosition - _player.Camera.GlobalPosition;
            _player.YawDeg = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)); _player.PitchDeg = Mathf.RadToDeg(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()));
            if (_frames == 820) _sendButtons |= 3;
            if (_frames == 899) GD.Print($"[net] walletcard: door open {_wcDoor.Open}, holding {inv.SelectedItem?.Data.Name ?? "nothing"}");
        }
    }

    /// <summary>Joiner --netannexshot=DIR: in front of the nearest annex cell's door plate, then inside the cell, a
    /// screenshot of each (is the plate there, is the room drawn?).</summary>
    void NetAnnexShotTick()
    {
        // --netstand=NUM: held 16 m to the side of that SCP's room, outside the room's own 14 m - are its loose creatures
        // still sent? (read with --looselog on both machines)
        if (_frames > 400 && CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netstand=")) is { } st && ScpcbD.Annex.Annex.Current is { } sa
            && sa.Modules.FirstOrDefault(x => x.Number == st[11..] && x.Root != null) is { } sm)
        {
            ScpcbD.Player.PlayerController.GodMode = true;
            var at = sm.W(new Vector3(sm.Width / 2 + 16, 0.1f, -2));
            if (_player.GlobalPosition.DistanceTo(at) > 1) _player.Teleport(at, 0);
            if (_frames % 300 == 0) GD.Print($"[net] netstand: at {_player.GlobalPosition:0.0}");
        }
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netannexshot=")) is not { } arg || ScpcbD.Annex.Annex.Current is not { } an) return;
        string dir = arg[15..];
        if (_frames == 650)
        {
            var m = an.Modules.Where(x => x.Root != null && x.Root.IsInsideTree()).OrderBy(x => x.W(Vector3.Zero).DistanceSquaredTo(_player.GlobalPosition)).FirstOrDefault();
            if (m == null) { GD.Print("[net] annexshot: no annex cells"); return; }
            _asMod = m;
            GD.Print($"[net] annexshot: SCP-{m.Number} door at {m.W(Vector3.Zero):0.0}, annex visible {an.Visible}, in grid {an.InGrid}");
            _player.Teleport(m.W(new Vector3(0.6f, 0.1f, -2.4f)), 0);
            _asLook = m.W(new Vector3(0.9f, 2.0f, 0));
        }
        if (_asMod == null) return;
        if (_frames > 650 && _frames < 760 || _frames > 770 && _frames < 900)
        {
            var d = _asLook - _player.Camera.GlobalPosition;
            _player.YawDeg = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)); _player.PitchDeg = Mathf.RadToDeg(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()));
        }
        if (_frames == 740) GetViewport().GetTexture().GetImage().SavePng(dir + "/annex_plate.png");
        if (_frames == 760)
        {
            _player.Teleport(_asMod.W(new Vector3(0, 0.1f, 1.0f)), 0);
            _asLook = _asMod.W(new Vector3(0, 1.4f, 4f));
        }
        if (_frames == 880)
        {
            GetViewport().GetTexture().GetImage().SavePng(dir + "/annex_inside.png");
            GD.Print($"[net] annexshot: inside at {_player.GlobalPosition:0.0}, annex visible {an.Visible}");
        }
    }
    ScpcbD.Annex.AnnexModule? _asMod; Vector3 _asLook;

    /// <summary>Joiner --nettesla=DIR: walked into the nearest tesla gate (god mode), screenshots as it fires.</summary>
    void NetTeslaTick()
    {
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--nettesla=")) is not { } arg) return;
        string dir = arg[11..];
        if (_frames == 650)
        {
            var r = _facility.Layout.Rooms.Where(x => x.Template.Name == "room2tesla" || x.Template.Name.StartsWith("room2tesla"))
                .OrderBy(x => Units.FromBlitz(x.X, x.Y, x.Z).DistanceTo(_player.GlobalPosition)).FirstOrDefault();
            if (r == null) { GD.Print("[net] tesla: none"); return; }
            var c = Units.FromBlitz(r.X, r.Y, r.Z);
            var along = new Vector3(Mathf.Sin(Mathf.DegToRad(r.Angle)), 0, Mathf.Cos(Mathf.DegToRad(r.Angle)));
            _player.Teleport(c + along * 1.6f + Vector3.Up * 0.1f, 0);
            _tsLook = c + Vector3.Up * 1.2f;
            GD.Print($"[net] tesla: room {r.Index} {r.Template.Name} at {c:0.0}, angle {r.Angle}");
            _tsOn = true;
        }
        if (!_tsOn) return;
        if (_frames > 650 && _frames < 1000)
        {
            var d = _tsLook - _player.Camera.GlobalPosition;
            _player.YawDeg = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)); _player.PitchDeg = Mathf.RadToDeg(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()));
        }
        if (_frames is 680 or 700 or 720 or 740 or 760 or 780) GetViewport().GetTexture().GetImage().SavePng($"{dir}/tesla_{_frames}.png");
    }
    bool _tsOn; Vector3 _tsLook;

    /// <summary>Joiner --netbodytest[=PNG]: stood over the nearest dead person, looking at them - is the search hand up?
    /// Then clicked (the host searches for us).</summary>
    void NetBodyTick()
    {
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netbodytest")) is not { } arg) return;
        if (_frames == 650)
        {
            int down = ScpcbD.World.Npcs.NpcHuman.All.Count(h => h.CanLoot);
            _btBody = ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.CanLoot && h.Visible && _facility.RoomAt(h.GlobalPosition) is { } rr && !rr.Template.Name.StartsWith("annex")).OrderBy(h => h.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
            GD.Print($"[net] bodytest: {down} bodies seen as down here; nearest {_btBody?.Name ?? "none"}");
            if (_btBody == null) return;
            var at = _btBody.GlobalPosition;
            Vector3 best = at + Vector3.Right;
            foreach (var dir in new[] { Vector3.Right, Vector3.Left, Vector3.Forward, Vector3.Back })
            {
                var to = at + dir * 1.0f + Vector3.Up * 0.5f;
                if (_player.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at + Vector3.Up * 0.5f, to, 1)).Count == 0) { best = at + dir * 1.0f; break; }
            }
            _player.Teleport(best + Vector3.Up * 0.1f, 0);
        }
        if (_btBody == null || !IsInstanceValid(_btBody)) return;
        if (_frames > 650 && _frames < 800)
        {
            var d = _btBody.GlobalPosition - _player.Camera.GlobalPosition;
            _player.YawDeg = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)); _player.PitchDeg = -Mathf.RadToDeg(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()));
        }
        if (_frames == 720)
        {
            GD.Print($"[net] bodytest: hand on {(_inventory.ClosestBody?.Body.Name ?? "nothing")}, item {_inventory.ClosestItem?.Data.Name ?? "-"}; body {_btBody.GlobalPosition:0.00} (dead {_btBody.IsDead}, vis {_btBody.IsVisibleInTree()}), cam {_player.Camera.GlobalPosition:0.00}, room {_facility.RoomAt(_btBody.GlobalPosition)?.Template.Name}");
            if (arg.Contains('=')) GetViewport().GetTexture().GetImage().SavePng(arg[(arg.IndexOf('=') + 1)..]);
        }
        if (_frames == 721)
        {
            var lb = (ScpcbD.World.Npcs.ILootable)_btBody; var cam = _player.Camera;
            var at = lb.Body.GlobalPosition;
            var hit = _player.GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(cam.GlobalPosition, at + Vector3.Up * 0.25f, ScpcbD.World.ItemNode.MapMask));
            GD.Print($"[net] bodytest: Body {lb.Body.Name} at {at:0.00} valid {IsInstanceValid(lb.Body)} canloot {lb.CanLoot} dist {cam.GlobalPosition.DistanceTo(at) / Units.BlitzToMeters:0.00} frustum {cam.IsPositionInFrustum(at)} ray {(hit.Count > 0 ? ((Node)hit["collider"]).Name : "clear")}");
        }
        if (_frames == 730) _sendButtons |= 3;
    }
    ScpcbD.World.Npcs.NpcHuman? _btBody;

    /// <summary>Host --netpuzzle: for the first joiner, SCP-007's chess starts (frame 500), then SCP-090's cube is put in
    /// their hands and used (frame 900). Joiner --netpuzzle=DIR: a chess move and getting up, a cube twist and closing,
    /// with screenshots.</summary>
    void NetPuzzleTick()
    {
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netpuzzle")) is not { } arg || ScpcbD.Annex.Annex.Current is not { } an) return;
        if (CoopNet.IsHost)
        {
            var r = _remotes.Values.FirstOrDefault(x => x.Pc is { Inv: not null });
            if (r?.Pc is not { Inv: { } inv } pc) return;
            if (_frames == 500)
            {
                var m = an.Modules.OfType<ScpcbD.Annex.Scp007>().FirstOrDefault();
                GD.Print($"[net] puzzle: SCP-007 {(m == null ? "not in this game" : "found")}");
                if (m != null) using (Players.FocusOn(pc)) m.GetType().GetMethod("StartChess", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(m, null);
            }
            if (_frames == 900)
            {
                var m = an.Modules.OfType<ScpcbD.Annex.Scp090>().FirstOrDefault();
                GD.Print($"[net] puzzle: SCP-090 {(m == null ? "not in this game" : "found")}");
                if (m == null) return;
                using (Players.FocusOn(pc))
                {
                    var b = pc.GlobalPosition / Units.BlitzToMeters;
                    var it = _facility.SpawnItem("SCP-090", "cube090", b.X, b.Y, -b.Z);
                    inv.PickItem(it);
                    GD.Print($"[net] puzzle: cube before {CubeHash(an.Ui!.Cube)}"); GD.Print($"[net] puzzle: cube used: {m.UseItem(it)}, playable {pc.Playable}");
                }
            }
            if (_frames is 1100 or 1300) GD.Print($"[net] puzzle f={_frames}: joiner playable {pc.Playable}, cube here {CubeHash(an.Ui!.Cube)}");
            return;
        }
        if (!arg.Contains('=') || an.Ui is not { } ui) return;
        string dir = arg[(arg.IndexOf('=') + 1)..];
        if (ui.Chess.Open && _pzChess == 0) { _pzChess = _frames; GD.Print($"[net] puzzle: chess open here f={_frames}"); }
        if (_pzChess > 0 && _frames == _pzChess + 30) { ui.Chess.TestMove("e2e4"); GD.Print("[net] puzzle: played e2e4"); }
        if (_pzChess > 0 && _frames == _pzChess + 150) GetViewport().GetTexture().GetImage().SavePng(dir + "/chess.png");
        if (_pzChess > 0 && _frames == _pzChess + 160) { ui.Chess.TestFinish(); GD.Print($"[net] puzzle: got up, chess open {ui.Chess.Open}"); }
        if (ui.Cube.Open && _pzCube == 0) { _pzCube = _frames; GD.Print($"[net] puzzle: cube open here f={_frames}, cube {CubeHash(ui.Cube)}"); }
        if (_pzCube > 0 && _frames == _pzCube + 30)
        {
            var bt = typeof(ScpcbD.Annex.CubeUi).GetMethod("BeginTurn", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            var ft = typeof(ScpcbD.Annex.CubeUi).GetMethod("FinishTurn", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            bt.Invoke(ui.Cube, new object[] { 1, 0, 1 }); ft.Invoke(ui.Cube, new object[] { true });
            GD.Print("[net] puzzle: twisted the cube");
        }
        if (_pzCube > 0 && _frames == _pzCube + 60) GetViewport().GetTexture().GetImage().SavePng(dir + "/cube.png");
        if (_pzCube > 0 && _frames == _pzCube + 90) { ui.Cube.Close(); GD.Print($"[net] puzzle: cube closed, playable {_player.Playable}, cube here {CubeHash(ui.Cube)}"); }
    }
    int _pzChess, _pzCube;
    static string CubeHash(ScpcbD.Annex.CubeUi c) => System.Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(c.State()))[..10];

    /// <summary>--netdebuff on both (user 2026-12-21: does a joiner's health stay theirs?): at frame 600 the host wounds
    /// and afflicts the first joiner (wounds, blood loss, 008, sanity, eye drops, stamina, irritated eyes, deafness,
    /// SCP-1025, a drink's blur, annex slowness, bleeding x2); at 900 the host itself. Each machine logs its own
    /// player every 100 frames.</summary>
    /// <summary>Test (--netaffl, host and joiner): the annex SCPs' afflictions are each player's own. At f600 the host
    /// gives the joined player a lost foot (072), a cut tendon (098), SCP-016 and SCP-020 and SCP-053's dread - through
    /// the modules' own fields, with the joiner in focus - then logs both players' values, the host's own HUD list and
    /// the joiner's (sent from the host); at f1100 the host is afflicted with 072 only.</summary>
    /// <summary>Test (--netscp[=from], host and joiner; user 2026-12-21 "check all SCPs against a joiner"): the joined
    /// player is taken into every annex SCP's room in turn (4 s each) while the host stands far off, and the host logs
    /// what leaked onto ITS player, screen and speakers (the joiner logs what it was sent: [net] body / annex hud).</summary>
    int _scpIdx = -1, _scpSlotF; string _scpBase = "";
    float _scpTint, _scpVig, _scpFade, _scpShake, _scpBlur; bool _scpFroze, _scpForce, _scpFov;
    void NetScpTick()
    {
        if (!CmdArgs.All.Any(a => a.StartsWith("--netscp")) || !CoopNet.IsHost || _frames < 500) return;
        var pc = _remotes.Values.FirstOrDefault(x => x.Pc != null)?.Pc;
        var an = ScpcbD.Annex.Annex.Current;
        if (pc == null || an == null) return;
        var mods = an.Modules.OrderBy(m => m.Number).ToList();
        const int Slot = 280;
        string HostState() => $"inj {_player.Injuries:0.00} blood {_player.Bloodloss:0} yaw {_player.YawDeg:0} pos {_player.GlobalPosition:0.0} stam {_player.Stamina:0}";
        void Report(ScpcbD.Annex.AnnexModule m)
        {
            var leaks = new System.Collections.Generic.List<string>();
            if (_scpTint > 0.02f) leaks.Add($"tint {_scpTint:0.00}");
            if (_scpVig > 0.02f) leaks.Add($"vignette {_scpVig:0.00}");
            if (_scpFade > 0.02f) leaks.Add($"fade {_scpFade:0.00}");
            if (_scpShake > 0.5f) leaks.Add($"shake {_scpShake:0.0}");
            if (_scpBlur > 1) leaks.Add($"blur {_scpBlur:0}");
            if (_scpFroze) leaks.Add("frozen");
            if (_scpForce) leaks.Add("forced walk");
            if (_scpFov) leaks.Add("fov");
            string now = HostState();
            if (now != _scpBase) leaks.Add($"body [{_scpBase}] -> [{now}]");
            if (System.Math.Abs(AudioServer.PlaybackSpeedScale - 1) > 0.001f) leaks.Add($"audio speed {AudioServer.PlaybackSpeedScale:0.00}");
            string hud; using (Players.FocusOn(_player)) hud = string.Join(",", ScpcbD.Annex.AnnexEffects.Debuffs.Select(d => { try { return d()?.label; } catch { return null; } }).Where(x => x != null));
            if (hud != "") leaks.Add($"host hud [{hud}]");
            var snd = ScpcbD.World.Sfx.Local2D.Distinct().ToList();
            if (snd.Count > 0) leaks.Add($"2D sounds here [{string.Join(", ", snd.Select(s => s.Split('\\', '/').Last()))}]");
            string jh; using (Players.FocusOn(pc)) jh = string.Join(",", ScpcbD.Annex.AnnexEffects.Debuffs.Select(d => { try { return d()?.label; } catch { return null; } }).Where(x => x != null));
            GD.Print($"[netscp] SCP-{m.Number}: joiner inside {(m.InsideLocal(m.L(pc.GlobalPosition)) ? "yes" : "NO")} joiner-hud [{jh}] | " + (leaks.Count == 0 ? "host clean" : "HOST LEAK: " + string.Join("; ", leaks)));
        }
        if (_scpIdx == -1)
        {
            string? from = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netscp="))?[9..];
            _scpIdx = from == null ? 0 : System.Math.Max(0, mods.FindIndex(m => m.Number == from));
            ScpcbD.World.Sfx.Track2D = true;
            GD.Print($"[netscp] {mods.Count} modules from SCP-{mods[_scpIdx].Number}; host at {_player.GlobalPosition:0}");
            _scpSlotF = _frames - Slot;
        }
        if (_scpIdx >= mods.Count) return;
        var cur = mods[_scpIdx];
        // sample the host's own screen and body every frame
        var fx = an.Ui.LocalFx;
        _scpTint = Mathf.Max(_scpTint, fx.tint); _scpVig = Mathf.Max(_scpVig, fx.vig); _scpFade = Mathf.Max(_scpFade, fx.fade);
        _scpShake = Mathf.Max(_scpShake, _player.CameraShake); _scpBlur = Mathf.Max(_scpBlur, _player.DrinkFx.BlurTimer);
        _scpFroze |= !_player.Playable; _scpForce |= _player.ForceMove > 0; _scpFov |= _player.FovOverride != null;
        if (_frames - _scpSlotF < Slot) return;
        if (_frames - _scpSlotF < Slot + 5 && _scpSlotF > 0 && _scpBase != "") { Report(cur); _scpIdx++; if (_scpIdx >= mods.Count) { GD.Print("[netscp] done"); return; } cur = mods[_scpIdx]; }
        // the next room: the joiner 2 m inside its door, facing in; the host's slate wiped
        _scpSlotF = _frames;
        var at = cur.W(new Vector3(0, 0.05f, 2.2f)); var look = cur.W(new Vector3(0, 0.05f, cur.Depth / 2));
        using (Players.FocusOn(pc)) pc.Teleport(at, Mathf.Atan2(-(look.X - at.X), -(look.Z - at.Z)));
        _scpTint = _scpVig = _scpFade = _scpShake = _scpBlur = 0; _scpFroze = _scpForce = _scpFov = false;
        _player.CameraShake = 0; _player.DrinkFx.BlurTimer = 0;
        ScpcbD.World.Sfx.Local2D.Clear();
        _scpBase = HostState();
        GD.Print($"[netscp] -> SCP-{cur.Number} at {at:0.0}");
    }

    /// <summary>Test (--netpropshot=NAME,DIR on both): at f900 each machine stands 2.5 m from the event prop NAME (the
    /// joiner's copy from the host: NetProp*_NAME) looking at it, and saves a screenshot at f960 (host.png / joiner.png).</summary>
    /// <summary>Test (--netfx on both): every 300 frames, the particle effects running on this machine (emitting and
    /// shown), by where they hang: an event prop, an annex room (its number) or elsewhere (the nearest scripted owner).</summary>
    int _blinkLogAt = -999; CpuParticles3D? _fxProbe;
    void NetFxTick()
    {
        if (CmdArgs.All.Contains("--netblinklog") && (_player.BlinkTimer < -1 || _player.LightBlink > 0.3f) && _frames - _blinkLogAt > 35)
        { _blinkLogAt = _frames; GD.Print($"[netblink] f{_frames} {(CoopNet.IsHost ? "host" : "joiner")}: eyes {_player.BlinkTimer:0.0} lights {_player.LightBlink:0.0} room {_player.Room?.Template.Name}"); }
        // --netfxspawn (host): at f600 a vent's smoke by the joined player, then off at f1200 - their machine should show it, then stop
        if (CmdArgs.All.Contains("--netfxspawn") && CoopNet.IsHost && _remotes.Values.FirstOrDefault()?.Pc is { } jp)
        {
            if (_frames == 600) { var g = jp.GlobalPosition + new Vector3(1, 2, 0); _fxProbe = ScpcbD.World.Smoke.Emit(_events, new Vector3(g.X, g.Y, -g.Z) / Units.BlitzToMeters, new Vector3(0, -1, 0), 0.05f, 0.007f, 20); GD.Print("[netfx] host: smoke made by the joiner"); }
            if (_frames == 1200 && _fxProbe != null) { _fxProbe.Emitting = false; GD.Print("[netfx] host: smoke off"); }
            // then under the lockroom's gas vent, alone (the host stays where it is)
            if (_frames == 1500 && _events.FirstVent() is { } vent) { jp.Teleport(vent, 0); GD.Print($"[netfx] host: the joiner under the gas vent at {vent}"); }
            if (_frames > 1500 && _frames % 140 == 0) GD.Print($"[netfx] host: the joiner's eyes sting {jp.EyeIrritation:0}, blur {jp.DrinkFx.BlurTimer:0}, alive {jp.KillTimer >= 0}");
        }
        if (!CmdArgs.All.Contains("--netfx") || _frames % 300 != 150) return;
        var counts = new System.Collections.Generic.SortedDictionary<string, int>();
        var at = CoopNet.IsHost ? (_remotes.Values.FirstOrDefault()?.Pc?.GlobalPosition ?? _player.GlobalPosition) : _player.GlobalPosition;   // around the joiner
        var roots = new System.Collections.Generic.Dictionary<Node, string>();
        foreach (var m in ScpcbD.Annex.Annex.Current?.Modules ?? new()) if (IsInstanceValid(m.Root)) roots[m.Root] = m.Number;
        void Walk(Node n, string owner)
        {
            if (n is ScpcbD.Game.Events.EventSystem) owner = "event";
            else if (roots.TryGetValue(n, out var num)) owner = "SCP-" + num;
            else if (n.GetScript().VariantType != Variant.Type.Nil && n is not GameRoot) owner = n.GetType().Name;
            if (n.Name.ToString().StartsWith("NetProp")) owner = "event(host copy)";
            bool on = (n is GpuParticles3D g ? g.Emitting : n is CpuParticles3D c && c.Emitting) && ((Node3D)n).GlobalPosition.DistanceTo(at) < 20;
            if (on) { var key = owner + (owner == "event" || owner.StartsWith("event(") ? ":" + n.Name : ""); counts[key] = (counts.TryGetValue(key, out var cn) ? cn : 0) + 1; }
            foreach (var ch in n.GetChildren()) Walk(ch, owner);
        }
        Walk(GetTree().Root, "-");
        GD.Print($"[netfx] f{_frames} {(CoopNet.IsHost ? "host" : "joiner")}: {counts.Values.Sum()} emitting | {string.Join(", ", counts.Select(kv => kv.Key + " x" + kv.Value))}");
    }

    void NetPropShotTick()
    {
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netpropshot=")) is not { } arg) return;
        var parts = arg[14..].Split(',', 2);
        if (_frames == 900 || _frames == 930)
        {
            var prop = _events.GetChildren().OfType<Node3D>().FirstOrDefault(n => n.Name.ToString() == parts[0] || n.Name.ToString().EndsWith("_" + parts[0]));
            if (_frames == 900) { var own = _events.GetChildren().Where(n => !n.Name.ToString().StartsWith("NetProp")).Select(n => $"{n.Name}({n.GetType().Name})").ToList(); GD.Print($"[net] propshot: this machine's own event children ({own.Count}): {string.Join(", ", own)}"); }
            GD.Print($"[net] propshot: {(prop == null ? "no prop " + parts[0] : prop.Name + " at " + prop.GlobalPosition.ToString("0.0"))} | {ScpcbD.Game.Events.EventPropSync.Census()}");
            if (prop == null) return;
            var at = prop.GlobalPosition + new Vector3(2.0f, 0, 1.5f);
            _player.Teleport(at with { Y = prop.GlobalPosition.Y - 0.6f }, Mathf.Atan2(-(prop.GlobalPosition.X - at.X), -(prop.GlobalPosition.Z - at.Z)));
            _player.SetPitch(-0.2f);
        }
        if (_frames == 960)
        {
            System.IO.Directory.CreateDirectory(parts[1]);
            GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(parts[1], CoopNet.IsHost ? "host.png" : "joiner.png"));
            GD.Print("[net] propshot saved");
        }
    }

    void NetAfflTick()
    {
        if (!CmdArgs.All.Contains("--netaffl") || _frames < 400) return;
        if (!CoopNet.IsHost) return;   // (the joiner's side: the vitals reader logs its annex HUD)
        var pc = _remotes.Values.FirstOrDefault(x => x.Pc != null)?.Pc;
        var an = ScpcbD.Annex.Annex.Current;
        if (pc == null || an == null) return;
        ScpcbD.Annex.AnnexModule? M(string n) => an.Modules.FirstOrDefault(m => m.Number == n);
        static void Set(object? m, string f, object v)
        {
            if (m == null) return;
            var fi = m.GetType().GetField(f, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static);
            fi?.SetValue(fi.IsStatic ? null : m, v);
        }
        if (_frames == 400) GD.Print($"[net] affl: modules here: {string.Join(" ", an.Modules.Select(m => m.Number))}");
        if (_frames == 600)
        {
            using var _ = Players.FocusOn(pc);
            Set(M("072"), "FootLost", true);
            Set(M("098"), "Cut", true); Set(M("098"), "CutInjuries", pc.Injuries); Set(M("098"), "CutBlood", pc.Bloodloss);
            Set(M("016"), "_inf", 0f);
            Set(M("020"), "_spores", 40f);
            Set(M("053"), "_paranoia", 50f);
            GD.Print("[net] affl: the joiner afflicted (072, 098, 016, 020, 053)");
        }
        if (_frames == 1100) { using var _ = Players.FocusOn(_player); Set(M("072"), "FootLost", true); GD.Print("[net] affl: the host afflicted (072)"); }
        if (_frames % 100 == 0 && _frames <= 1500)
        {
            string V(PlayerController p) => string.Join(" ", new[] { "Scp072.FootLost", "Scp098.Cut", "Scp016._inf", "Scp020._spores", "Scp053._paranoia", "Scp053.Level" }
                .Select(n => $"{n.Split('.')[0][3..]}{n.Split('.')[1]}={ScpcbD.Annex.AnnexAfflictions.ValueOf(p, n)}"));
            string hud;
            using (Players.FocusOn(_player))
                hud = string.Join(", ", ScpcbD.Annex.AnnexEffects.Debuffs.Select(d => { try { return d()?.label; } catch { return null; } }).Where(x => x != null))
                    + $" | bio {ScpcbD.Annex.AnnexEffects.Contagion():0.00} | 053 {ScpcbD.Annex.Scp053.Level:0} | nosprint {PlayerController.SprintBlocks.Exists(f => f())}";
            GD.Print($"[net] affl f={_frames} swaps {ScpcbD.Annex.AnnexAfflictions.Swaps} ({ScpcbD.Annex.AnnexAfflictions.Slots} fields, {ScpcbD.Annex.AnnexAfflictions.SwapTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / System.Math.Max(1, _frames):0.000} ms/frame avg)\n  HOST   {V(_player)}\n  JOINER {V(pc)}\n  host's own HUD: {hud}");
        }
    }

    void NetDebuffTick()
    {
        if (!CmdArgs.All.Contains("--netdebuff") || _frames < 500) return;
        static void Afflict(PlayerController p)
        {
            using var _ = Players.FocusOn(p);
            p.Injuries += 1.2f; p.Bloodloss = 15; p.Infect = 5; p.Sanity = -250;
            p.BlinkEffect = 0.5f; p.BlinkEffectTimer = 70 * 30; p.StaminaEffect = 2f; p.StaminaEffectTimer = 70 * 30;
            p.EyeIrritation = 600; p.Deaf = true; p.Scp1025State[0] = 0.5f;
            ScpcbD.Player.Drinks.BlurTimer = 700;
            ScpcbD.Annex.AnnexEffects.Slow(0.4f, 70 * 30);
            PlayerController.BleedMult = 2f;
        }
        if (CoopNet.IsHost)
        {
            var pc = _remotes.Values.FirstOrDefault(x => x.Pc != null)?.Pc;
            if (_frames == 600 && pc != null) { Afflict(pc); GD.Print("[net] debuff: the joiner afflicted (host side)"); }
            if (_frames == 900) { Afflict(_player); GD.Print("[net] debuff: the host afflicted"); }
            if (_frames % 100 == 0 && _frames <= 1100) GD.Print($"[net] debuff f={_frames} HOST {DebuffDesc(_player)} | host's copy of joiner {(pc == null ? "-" : DebuffDesc(pc))}");
        }
        else if (_frames % 100 == 0 && _frames <= 1200) GD.Print($"[net] debuff f={_frames} JOINER {DebuffDesc(_player)}");
    }
    static string DebuffDesc(PlayerController p) =>
        $"inj {p.Injuries:0.0} blood {p.Bloodloss:0} 008 {p.Infect:0} san {p.Sanity:0} blinkfx {p.BlinkEffect:0.0} stamfx {p.StaminaEffect:0.0} eyes {p.EyeIrritation:0} deaf {(p.Deaf ? 1 : 0)} 1025 {p.Scp1025State[0]:0.0} blur {p.DrinkFx.BlurTimer:0} slow {p.SlowTimerOwn:0} spd {p.SpeedMult:0.00} bleed {p.BleedMultOwn:0.0}";

    void NetInvCycleTick()
    {
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netinvcycle")) is not { } arg || _frames < 700) return;
        string? dir = arg.Contains('=') ? arg[(arg.IndexOf('=') + 1)..] : null;
        int n = (_frames - 700) / 400, ph = (_frames - 700) % 400;
        if (n >= _inventory.Slots.Length) return;
        var it = _inventory.Slots[n];
        if (it == null) { if (ph == 0) GD.Print($"[net] invcycle: slot {n} empty"); return; }
        string tn = it.Data.TempName;
        var ui = ScpcbD.Annex.Annex.Current?.Ui;
        string State() => $"holding {_inventory.SelectedItem?.Data.TempName ?? "-"}, gas mask {_player.WearingGasMask}, vest {_player.WearingVest}, annex doc {(ui?.DocOpen == true ? "open" : "shut")}, box {(_inventory.OtherOpen?.Data.TempName ?? "-")}";
        void Use() { _inventory.PlayPickSound(it); _inventory.CloseForUse(); _inventory.SelectedItem = null; Inventory.NetAct?.Invoke(new PlayerAct(PlayerActKind.Use, n)); }   // (as the screen's double-click does)
        void Away()
        {
            if (ui?.DocOpen == true) { var click = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true }; Input.ParseInputEvent(click); }
            if (_inventory.OtherOpen != null) _inventory.CloseContainer();
            if (_inventory.SelectedItem != null) { _inventory.SelectedItem = null; Inventory.NetAct?.Invoke(new PlayerAct(PlayerActKind.Deselect)); }
        }
        bool box = Inventory.IsBox(it.Data);
        switch (ph)
        {
            case 0: GD.Print($"[net] invcycle: --- {it.Data.Name} ({tn}) ---"); if (box) _inventory.OpenContainer(it); else Use(); break;
            case 100:
                GD.Print($"[net] invcycle: {tn} used: {State()}");
                if (dir != null) GetViewport().GetTexture().GetImage().SavePng($"{dir}/cycle_{n}_{tn}.png");
                break;
            case 120: Away(); break;
            case 190: GD.Print($"[net] invcycle: {tn} put away: {State()}"); break;
            case 200: if (box) _inventory.OpenContainer(it); else Use(); break;
            case 290: GD.Print($"[net] invcycle: {tn} used again: {State()}"); break;
            case 300: if (!box) Use(); break;   // once more while it's still held (a wearable: taken off)
            case 380: GD.Print($"[net] invcycle: {tn} used while held: {State()}"); break;
            case 390: Away(); if (_player.WearingGasMask > 0 || _player.WearingVest > 0) { } break;
        }
    }
}
