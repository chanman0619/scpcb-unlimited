using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// Co-op test players (phase 1 of multiplayer, 2026-12-20): <c>--mpbots=N[,mode]</c> adds N extra players (up to 3, four
/// in all) driven by <see cref="CoopBot"/> instead of a keyboard, so the single-player systems can be watched handling
/// more than one player before any networking exists. Modes:
///  - follow (default): they trail the local player along the path the player walked
///  - spread: each is put in a different room away from the player and stands there (events, SCPs and NPCs that
///    should now act on them without the local player near)
/// <c>--mplog</c> prints every player's room and state every 2 s, what NPCs target, and messages meant for them.
/// </summary>
public partial class GameRoot
{
    static readonly string? _mpArg = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--mpbots="));
    static readonly bool _mpLog = CmdArgs.All.Contains("--mplog");
    bool _mpSpawned;

    void CoopBotsTick()
    {
        Chase096Tick();
        if (_mpArg == null) return;
        if (!_mpSpawned && _frames == 20) { _mpSpawned = true; SpawnCoopBots(); }
        if (_mpLog && _mpSpawned && _frames % 120 == 0) CoopLog();
        if (_mpSpawned && CmdArgs.All.Contains("--mpdoortest")) DoorTest();
        if (_mpSpawned && CmdArgs.All.Contains("--mpacttest")) ActTest();
        if (_mpSpawned && CmdArgs.All.Contains("--mpfighttest")) FightTest();
        if (_mpSpawned && CmdArgs.All.Contains("--mpclicktest")) ClickTest();
        if (_mpSpawned && CmdArgs.All.Contains("--mp914test")) Test914();
        // --mpmenutest: the local inventory opened in co-op - the world must keep going, only the local body stops
        if (_mpSpawned && CmdArgs.All.Contains("--mpmenutest") && Players.All.Count > 1)
        {
            var bot = Players.All[1];
            if (_frames == 100) { _mtBot = bot.GlobalPosition; _mtFrames = Engine.GetPhysicsFrames(); _inventory.ToggleInventory(); Input.ActionPress("move_forward"); _mtMe = _player.GlobalPosition; }
            if (_frames == 220) GD.Print($"mpmenutest: inv open {_inventory.InvOpen} tree paused {GetTree().Paused} menu {ScpcbD.Core.Menus.LocalOpen} | physics ran {Engine.GetPhysicsFrames() - _mtFrames} frames | bot moved {bot.GlobalPosition.DistanceTo(_mtBot):0.00}m | local moved {_player.GlobalPosition.DistanceTo(_mtMe):0.00}m holding forward");
            if (_frames == 230) { _inventory.ToggleInventory(); _mtMe = _player.GlobalPosition; }
            if (_frames == 300) { Input.ActionRelease("move_forward"); GD.Print($"mpmenutest closed: tree paused {GetTree().Paused} menu {ScpcbD.Core.Menus.LocalOpen} local moved {_player.GlobalPosition.DistanceTo(_mtMe):0.00}m after closing"); }
        }
        // --mpinvcheck: player 2 picks up and holds a P90; code focused on each player must see that player's inventory
        if (_mpSpawned && _frames == 60 && CmdArgs.All.Contains("--mpinvcheck") && Players.All.Count > 1 && Players.All[1].Inv is { } binv)
        {
            var bot = Players.All[1];
            var gun = _facility.SpawnItem(ScpcbD.World.Guns.P90Name, ScpcbD.World.Guns.P90, bot.GlobalPosition.X / Units.BlitzToMeters, bot.GlobalPosition.Y / Units.BlitzToMeters, -bot.GlobalPosition.Z / Units.BlitzToMeters);
            using (Players.FocusOn(bot)) { binv.PickItem(gun); binv.SelectedItem = gun; }
            foreach (var p in Players.All)
                using (Players.FocusOn(p))
                {
                    bool npc = ScpcbD.World.Npcs.NpcHuman.Inventory == p.Inv, annex = ScpcbD.Annex.Annex.Current?.Inventory == p.Inv, ev = _events.Inventory == p.Inv;
                    GD.Print($"mpinvcheck: focus player {p.Slot}: npc {npc} annex {annex} events {ev} held {ScpcbD.World.Npcs.NpcHuman.Inventory?.SelectedItem?.Data.TempName ?? "-"} local ui {_inventory.SelectedItem?.Data.TempName ?? "-"}");
                }
        }
        // --mpkillbot=N: player 2 dies at frame N (what the local player sees and hears of someone else's death)
        if (_mpKillAt > 0 && _frames == _mpKillAt && Players.All.Count > 1) { GD.Print("mp: killing player 1"); Players.All[1].Kill("Test death (--mpkillbot)."); }
        if (_mpKillAt > 0 && _frames == _mpKillAt + 140 && Players.All.Count > 1)
        {
            var body = Players.All[1];
            var near = _facility.Items.Where(i => IsInstanceValid(i) && !i.Data.Picked && i.Visible && i.GlobalPosition.DistanceTo(body.GlobalPosition) < 1.5f).ToList();
            GD.Print($"mp: by player 1's body: {string.Join(",", near.Select(i => i.Data.TempName + "@" + i.GlobalPosition.DistanceTo(body.GlobalPosition).ToString("0.0") + "m y" + (i.GlobalPosition.Y - body.GlobalPosition.Y).ToString("0.00")))}; its slots now {body.Inv?.Slots.Count(x => x != null)}");
            if (near.FirstOrDefault() is { } first) { _inventory.PickItem(first); GD.Print($"mp: local picked up {first.Data.TempName}: local slots [{string.Join(",", _inventory.Slots.Where(x => x != null).Select(x => x!.Data.TempName))}]"); }
        }
        if (_mpKillAt > 0 && _frames > _mpKillAt && _frames < _mpKillAt + 400 && _frames % 40 == 0)
            GD.Print($"mp after death f={_frames}: local kill {_player.KillTimer:0} playable {_player.Playable} darkA {_player.DarkA:0.00} msg \"{Messages.Text}\" paused {GetTree().Paused} bot kill {Players.All[1].KillTimer:0}");
        if (CmdArgs.All.Contains("--mpblinklog") && _frames > 250 && _frames < 480)
            foreach (var p in Players.All) GD.Print($"mpblink f={_frames} p{p.Slot} blink {p.BlinkTimer:0.0} fall {p.FallTimer:0} kill {p.KillTimer:0} playable {p.Playable} eyes {(p.EyesClosed ? "shut" : "open")}");
        // what the bots wear and carry, as the host works it out for players (test: --botgear=Gun,GasMask,... set outright)
        foreach (var b in Players.All)
        {
            if (b == _player) continue;
            b.Gear = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--botgear=")) is { } bg
                ? bg[10..].Split(',').Aggregate(GearBits.None, (acc, s) => System.Enum.TryParse<GearBits>(s, true, out var f) ? acc | f : acc)
                : PlayerGear.Of(b, b.Inv);
        }
        // --tagshot=front|back: the first bot stood 1.4 m in front of the camera, facing it or turned away (the name on its shirt)
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--tagshot=")) is { } ts && _frames >= 60 && _frames % 10 == 0 && Players.All.Count > 1)
        {
            var bot = Players.All[1];
            var feet = new Vector3(0, 0.3f * Units.BlitzToMeters + 0.05f, 0);
            if (_frames == 60)
            {
                var fwd = (-_player.GlobalBasis.Z with { Y = 0 }).Normalized();
                bot.Teleport(_player.GlobalPosition - feet + fwd * 0.75f, _player.Rotation.Y);
                // a lamp by the camera, so the body can be seen (the rooms are dim)
                var lamp = new OmniLight3D { OmniRange = 4, LightEnergy = 2.2f }; AddChild(lamp); lamp.GlobalPosition = _player.Camera.GlobalPosition + Vector3.Up * 0.3f;
            }
            // the front: PlayerAvatar draws the body turned round (its own look keeps turning it back)
            _player.SetPitch(-0.25f);
        }
        if (_mpQuit > 0 && _frames == _mpQuit) { CoopLog(); GD.Print("mp: done"); ScpcbD.Core.FastExit.Quit(GetTree()); }
    }
    static readonly int _mpKillAt = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--mpkillbot=")) is { } k ? int.Parse(k[12..]) : 0;
    /// <summary>--mpquit=N: end the test run at frame N.</summary>
    static readonly int _mpQuit = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--mpquit=")) is { } q ? int.Parse(q[9..]) : 0;

    void SpawnCoopBots()
    {
        var spec = _mpArg![9..].Split(',');
        int n = Mathf.Clamp(int.TryParse(spec[0], out var v) ? v : 1, 1, Players.Max - 1);
        string mode = spec.Length > 1 ? spec[1] : "follow";
        var rng = new System.Random(LastSeed?.GetHashCode() ?? 1);
        var rooms = _facility.Layout.Rooms.Where(r => r.Template.Name.StartsWith("room2") && !r.Template.Name.Contains("elevator")
            && Units.FromBlitz(r.X, r.Y, r.Z).DistanceTo(_player.GlobalPosition) > 25).OrderBy(_ => rng.Next()).ToList();
        if (_mpLog) Messages.ForOther = (p, t, _) => GD.Print($"mp: message for player {p.Slot}: \"{t}\"");
        for (int i = 0; i < n; i++)
        {
            var bot = new PlayerController { Name = $"Player{i + 2}", IsLocal = false, ProcessMode = ProcessModeEnum.Pausable };
            bot.Threatened = () => UnderThreat(bot);
            Players.Add(bot);
            AddChild(bot);
            // their own inventory: no screen, the same world items
            bot.Inv = new Inventory { Name = $"Inventory{i + 2}", Player = bot, WorldItems = _facility.Items, ProcessMode = ProcessModeEnum.Pausable };
            AddChild(bot.Inv);
            bot.Act = new Interaction { Name = $"Interaction{i + 2}", Player = bot, Facility = _facility, Inventory = bot.Inv, ProcessMode = ProcessModeEnum.Pausable };
            AddChild(bot.Act);
            AddChild(new Melee { Name = $"Melee{i + 2}", Player = bot, Interaction = bot.Act, Inventory = bot.Inv, ProcessMode = ProcessModeEnum.Pausable });
            AddChild(new PlayerGun { Name = $"PlayerGun{i + 2}", Player = bot, Interaction = bot.Act, Inventory = bot.Inv, ProcessMode = ProcessModeEnum.Pausable });
            // (test: --botlook=F;SKIN;UNIFORM;FACE the bots' look)
            PlayerAvatar.Attach(bot, $"Bot{i + 2}", CmdArgs.All.FirstOrDefault(a => a.StartsWith("--botlook=")) is { } bl ? CoopLook.Parse(bl[10..]) : null);
            var side = _player.GlobalBasis.X * ((i % 2 == 0 ? 1 : -1) * (0.7f + 0.5f * (i / 2)));
            if (mode == "spread" && i < rooms.Count)
            {
                var r = rooms[i];
                bot.Teleport(Units.FromBlitz(r.X, r.Y + 0.05f, r.Z), (float)rng.NextDouble() * Mathf.Tau);
                bot.Room = r;
            }
            else { bot.Teleport(_player.GlobalPosition - new Vector3(0, 0.3f * Units.BlitzToMeters + 0.05f, 0) + side + _player.GlobalBasis.Z * 0.8f, _player.Rotation.Y); bot.Room = _player.Room; }
            AddChild(new CoopBot { Name = $"CoopBot{i + 2}", Bot = bot, Leader = _player, Follow = mode != "spread", ProcessMode = ProcessModeEnum.Pausable });
            GD.Print($"mp: player {bot.Slot} joined ({mode}) at {_facility.RoomAt(bot.GlobalPosition)?.Template.Name ?? "-"} {bot.GlobalPosition.ToString("0.0")}");
        }
    }

    // ---- --mpdoortest: player 2 at a keycard door: presses empty-handed (stays shut), then with the card (opens)
    DoorNode? _dtDoor; int _dtBtn;
    void DoorTest()
    {
        var bot = Players.All.Count > 1 ? Players.All[1] : null;
        var cb = GetChildren().OfType<CoopBot>().FirstOrDefault();
        if (bot?.Act == null || bot.Inv == null || cb == null) return;
        if (_frames == 100)
        {
            _dtDoor = _facility.Doors.Where(d => d.Data.KeyCard is >= 1 and <= 3 && d.Data.Code == "" && !d.Open && !d.Locked && d.ButtonPicks[0] != null)
                .OrderBy(d => d.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
            if (_dtDoor == null) { GD.Print("mpdoortest: no keycard door"); return; }
            var b = _dtDoor.ButtonPicks[0]!.GlobalPosition;
            var away = (_dtDoor.ButtonPicks[0]!.GlobalPosition - _dtDoor.GlobalPosition) with { Y = 0 };
            var stand = b + away.Normalized() * 0.45f * Units.BlitzToMeters;
            bot.Teleport(stand with { Y = _dtDoor.GlobalPosition.Y + 0.05f }, 0);
            bot.Room = _facility.RoomAt(bot.GlobalPosition) ?? bot.Room;
            cb.Hold = true;
            GD.Print($"mpdoortest: door #{_facility.Doors.IndexOf(_dtDoor)} needs level {_dtDoor.Data.KeyCard}, player {bot.Slot} at its button");
        }
        if (_dtDoor == null || _frames < 100) return;
        // look at the button every tick
        var eye = bot.Camera.GlobalPosition; var bp = _dtDoor.ButtonPicks[0]!.GlobalPosition; var d = bp - eye;
        var look = new PlayerInput { HasLook = true, Yaw = Mathf.Atan2(-d.X, -d.Z), Pitch = Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()) };
        bool press = _frames is 160 or 260;
        if (_frames == 200)
        {
            var card = _facility.SpawnItem($"Level {_dtDoor.Data.KeyCard} Key Card", $"key{_dtDoor.Data.KeyCard}", bot.GlobalPosition.X / Units.BlitzToMeters, bot.GlobalPosition.Y / Units.BlitzToMeters, -bot.GlobalPosition.Z / Units.BlitzToMeters);
            using (Players.FocusOn(bot)) { bot.Inv.PickItem(card); bot.Inv.SelectedItem = card; }
        }
        cb.HoldCmd = look with { UsePress = press };
        if (_frames is 159 or 259) GD.Print($"mpdoortest f={_frames}: closest door {(bot.Act.ClosestDoor == _dtDoor ? "this" : bot.Act.ClosestDoor == null ? "none" : "other")} held {bot.Inv.SelectedItem?.Data.TempName ?? "-"}");
        if (_frames is 230 or 330) GD.Print($"mpdoortest f={_frames}: door open {_dtDoor.Open} (local inv held {_inventory.SelectedItem?.Data.TempName ?? "-"})");
    }

    // ---- --mpacttest: player 2's inventory and keypad commands (what their screens would send)
    DoorNode? _atDoor;
    void ActTest()
    {
        var bot = Players.All.Count > 1 ? Players.All[1] : null;
        var cb = GetChildren().OfType<CoopBot>().FirstOrDefault();
        if (bot?.Inv is not { } inv || cb == null) return;
        string State() => $"slots [{string.Join(",", inv.Slots.Select(x => x?.Data.TempName ?? "_"))}] held {inv.SelectedItem?.Data.TempName ?? "-"} mask {bot.WearingGasMask} inj {bot.Injuries:0.00} | local slots [{string.Join(",", _inventory.Slots.Where(x => x != null).Select(x => x!.Data.TempName))}] mask {_player.WearingGasMask} inj {_player.Injuries:0.00}";
        ItemNode Give(string n, string t) { var b = bot.GlobalPosition / Units.BlitzToMeters; var it = _facility.SpawnItem(n, t, b.X, b.Y, -b.Z); using (Players.FocusOn(bot)) inv.PickItem(it); return it; }
        switch (_frames)
        {
            case 80:
                cb.Hold = true; cb.HoldCmd = new PlayerInput { HasLook = true, Yaw = bot.Rotation.Y };
                Give("Gas Mask", "gasmask"); Give("9V Battery", "bat"); var r = Give("Radio Transceiver", "radio"); r.Data.State = 0;
                Give("First Aid Kit", "firstaid"); Give("Level 1 Key Card", "key1");
                bot.Injuries = 2f; _player.Injuries = 2f;
                GD.Print($"mpacttest start: {State()}"); break;
            case 100: bot.Acts.Enqueue(new PlayerAct(PlayerActKind.Use, 0)); break;
            case 130: GD.Print($"mpacttest after use mask: {State()}"); bot.Acts.Enqueue(new PlayerAct(PlayerActKind.Combine, 1, 2)); break;
            case 150: GD.Print($"mpacttest after battery->radio: {State()} radio state {inv.Slots.FirstOrDefault(x => x?.Data.TempName == "radio")?.Data.State}"); bot.Acts.Enqueue(new PlayerAct(PlayerActKind.Use, 0)); break;   // mask off again (first aid can't be used in one)
            case 170: bot.Acts.Enqueue(new PlayerAct(PlayerActKind.Use, System.Array.FindIndex(inv.Slots, x => x?.Data.TempName == "firstaid"))); break;
            case 600: GD.Print($"mpacttest after first aid: {State()}"); bot.Acts.Enqueue(new PlayerAct(PlayerActKind.Drop, System.Array.FindIndex(inv.Slots, x => x?.Data.TempName == "key1"))); break;
            case 620:
                var key = _facility.Items.FirstOrDefault(x => x.Data.TempName == "key1" && !x.Data.Picked && x.GlobalPosition.DistanceTo(bot.GlobalPosition) < 3);
                GD.Print($"mpacttest after drop: {State()} key on floor {(key != null ? key.GlobalPosition.DistanceTo(bot.GlobalPosition).ToString("0.0") + "m away" : "NOT FOUND")}");
                _atDoor = _facility.Doors.Where(d => d.Data.Code != "" && !d.Open && d.ButtonPicks[0] != null).OrderBy(d => d.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
                if (_atDoor == null) { GD.Print("mpacttest: no keypad door"); break; }
                var b0 = _atDoor.ButtonPicks[0]!.GlobalPosition; var away = (b0 - _atDoor.GlobalPosition) with { Y = 0 };
                bot.Teleport((b0 + away.Normalized() * 0.45f * Units.BlitzToMeters) with { Y = _atDoor.GlobalPosition.Y + 0.05f }, 0);
                bot.Room = _facility.RoomAt(bot.GlobalPosition) ?? bot.Room;
                GD.Print($"mpacttest: keypad door #{_facility.Doors.IndexOf(_atDoor)} code {_atDoor.Data.Code} locked {_atDoor.Locked}"); break;
        }
        if (_atDoor != null && _frames > 620)
        {
            var d = _atDoor.ButtonPicks[0]!.GlobalPosition - bot.Camera.GlobalPosition;
            cb.HoldCmd = new PlayerInput { HasLook = true, Yaw = Mathf.Atan2(-d.X, -d.Z), Pitch = Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()), UsePress = _frames == 660 };
            if (_frames == 680) { GD.Print($"mpacttest keypad: in reach {bot.Act?.ClosestDoor == _atDoor}, local keypad open {ScpcbD.Core.Menus.LocalOpen}"); bot.Acts.Enqueue(new PlayerAct(PlayerActKind.Code, Code: "0000")); }
            if (_frames == 700) { GD.Print($"mpacttest wrong code: open {_atDoor.Open}"); bot.Acts.Enqueue(new PlayerAct(PlayerActKind.Code, Code: _atDoor.Data.Code)); }
            if (_frames == 800) GD.Print($"mpacttest right code: open {_atDoor.Open}");
        }
    }

    // ---- --mpfighttest: player 2 punches a Class-D, then shoots one with a P90
    ScpcbD.World.Npcs.NpcHuman? _ftTarget; ItemNode? _ftGun;
    void FightTest()
    {
        var bot = Players.All.Count > 1 ? Players.All[1] : null;
        var cb = GetChildren().OfType<CoopBot>().FirstOrDefault();
        if (bot?.Inv is not { } inv || cb == null) return;
        var gunNode = GetChildren().OfType<PlayerGun>().FirstOrDefault(g => g.Player == bot);
        string Who(ScpcbD.World.Npcs.NpcHuman h) => $"{h.Name} hp {h.Health:0} dead {h.IsDead} about player {h.Player?.Slot}";
        string Hostile() => $"hostile: local {_player.GuardHostile:0} bot {bot.GuardHostile:0}";
        if (_frames == 80 || (_frames == 400 && _ftTarget != null))
        {
            _ftTarget = ScpcbD.World.Npcs.NpcHuman.All.Where(h => IsInstanceValid(h) && !h.IsDead && h.Visible && h.Type == ScpcbD.World.Npcs.NpcHuman.Kind.ClassD && h.Autonomous && !h.Undying && !ScpcbD.World.ScpAttack.Immune(h))
                .OrderBy(h => h.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
            if (_ftTarget == null) { GD.Print("mpfighttest: no Class-D"); return; }
            cb.Hold = true;
            var away = (bot.GlobalPosition - _ftTarget.GlobalPosition) with { Y = 0 };
            bot.Teleport(_ftTarget.GlobalPosition + (away.LengthSquared() > 0.01f ? away.Normalized() : Vector3.Forward) * (_frames == 80 ? 1.0f : 3.0f) + Vector3.Up * 0.1f, 0);
            bot.Room = _facility.RoomAt(bot.GlobalPosition) ?? bot.Room;
            GD.Print($"mpfighttest f={_frames}: {Who(_ftTarget)} | local {_player.GlobalPosition.DistanceTo(_ftTarget.GlobalPosition):0.0}m bot {bot.GlobalPosition.DistanceTo(_ftTarget.GlobalPosition):0.0}m");
        }
        if (_ftTarget == null || _frames < 80) return;
        bool tranq = CmdArgs.All.Contains("--mpfighttest=tranq") || CmdArgs.All.Contains("--mptranq");
        if (_frames == 380)
        {
            var b = bot.GlobalPosition / Units.BlitzToMeters;
            if (tranq)
            {
                _ftGun = _facility.SpawnItem("Tranquilizer Pistol", ScpcbD.Annex.TranqGun.Gun, b.X, b.Y, -b.Z); _ftGun.Data.State = 1;
                var dart = _facility.SpawnItem("Tranquilizer Dart", ScpcbD.Annex.TranqGun.Dart, b.X, b.Y, -b.Z);
                using (Players.FocusOn(bot)) { inv.PickItem(dart); inv.PickItem(_ftGun); inv.SelectedItem = _ftGun; }
            }
            else
            {
                _ftGun = _facility.SpawnItem(ScpcbD.World.Guns.P90Name, ScpcbD.World.Guns.P90, b.X, b.Y, -b.Z);
                _ftGun.Data.State = 50; _ftGun.Data.State2 = 50;
                using (Players.FocusOn(bot)) { inv.PickItem(_ftGun); inv.SelectedItem = _ftGun; }
            }
        }
        var aim = _ftTarget.GlobalPosition + Vector3.Up * 1.1f - bot.Camera.GlobalPosition;
        bool punch = _frames >= 100 && _frames < 380 && (_frames % 50) < 6;   // short clicks: punches
        bool fire = tranq ? _frames is >= 440 and < 446 or >= 640 and < 646 : _frames >= 440 && _frames < 520;
        bool reload = tranq && _frames is >= 470 and < 476;
        cb.HoldCmd = new PlayerInput { HasLook = true, Yaw = Mathf.Atan2(-aim.X, -aim.Z), Pitch = Mathf.Atan2(aim.Y, new Vector2(aim.X, aim.Z).Length()), UseHeld = punch || fire, Reload = reload };
        if (tranq && _frames is 460 or 630 or 700) GD.Print($"mpfighttest tranq f={_frames}: {Who(_ftTarget)} knocked out {_ftTarget.KnockedOut:0} | pistol loaded {_ftGun?.Data.State} darts left {inv.Slots.Count(x => x?.Data.TempName == ScpcbD.Annex.TranqGun.Dart)}");
        if (_frames is 200 or 379 or 440 or 530 or 700) GD.Print($"mpfighttest f={_frames}: {Who(_ftTarget)} | {Hostile()} | bot shots {gunNode?.ShotsFired} stamina {bot.Stamina:0} | local shots {_gun?.ShotsFired}");
    }

    Vector3 _mtBot, _mtMe; ulong _mtFrames;

    // ---- --mp914test: player 2 at SCP-914 grabs the knob and drags it round (the local player elsewhere)
    void Test914()
    {
        var bot = Players.All.Count > 1 ? Players.All[1] : null;
        var cb = GetChildren().OfType<CoopBot>().FirstOrDefault();
        if (bot == null || cb == null) return;
        var r914 = _facility.Layout.Rooms.FirstOrDefault(r => r.Template.Name == "914");
        if (_frames == 90)
        {
            if (r914 == null || _events.Knob914 is not { } knob) { GD.Print($"mp914test: no 914 room/knob ({r914 != null})"); return; }
            var space = GetWorld3D().DirectSpaceState;
            for (int k = 0; k < 16; k++)
            {
                var dir = new Vector3(Mathf.Cos(k * Mathf.Tau / 16), 0, Mathf.Sin(k * Mathf.Tau / 16));
                var eye = knob.GlobalPosition + dir * 0.6f * Units.BlitzToMeters;
                var floor = space.IntersectRay(ScpcbD.Core.Ray.Q(eye, eye + Vector3.Down * 3f, 1));
                if (floor.Count == 0) continue;
                var feet = (Vector3)floor["position"];
                var cam = feet + Vector3.Up * (bot.Camera.GlobalPosition.Y - bot.GlobalPosition.Y + 0.3f * Units.BlitzToMeters);
                var hit = space.IntersectRay(ScpcbD.Core.Ray.Q(cam, knob.GlobalPosition, 1));
                if (hit.Count > 0 && ((Vector3)hit["position"]).DistanceTo(knob.GlobalPosition) > 0.3f) continue;   // its own shape is fine
                bot.Teleport(feet + Vector3.Up * 0.05f, 0); bot.Room = r914; cb.Hold = true;
                GD.Print($"mp914test: bot by the knob ({cam.DistanceTo(knob.GlobalPosition) / Units.BlitzToMeters:0.00} units), local in {_player.Room?.Template.Name}, setting {_events.Setting914}");
                break;
            }
        }
        if (_frames < 90 || _events.Knob914 is not { } kn) return;
        var to = kn.GlobalPosition - bot.Camera.GlobalPosition;
        bool drag = _frames >= 150 && _frames < 200;
        cb.HoldCmd = new PlayerInput { HasLook = true, Yaw = Mathf.Atan2(-to.X, -to.Z), Pitch = Mathf.Atan2(to.Y, new Vector2(to.X, to.Z).Length()), UseHeld = drag, UsePress = _frames == 150, DragX = drag ? -1.5f : 0 };
        if (_frames is 149 or 175 or 199 or 260) GD.Print($"mp914test f={_frames}: grab {_events.Grab914} setting {_events.Setting914}");
    }

    // ---- --mpclicktest: player 2 works the annex click spots nearest the local player, one after another
    ScpcbD.Annex.Annex.Clickable? _ctSpot; int _ctTried;
    readonly HashSet<ScpcbD.Annex.Annex.Clickable> _ctDone = new();
    void ClickTest()
    {
        var bot = Players.All.Count > 1 ? Players.All[1] : null;
        var cb = GetChildren().OfType<CoopBot>().FirstOrDefault();
        if (bot == null || cb == null || ScpcbD.Annex.Annex.Current is not { } ax || _frames < 100) return;
        if ((_frames - 100) % 90 == 0 && _ctTried < 6)
        {
            _ctSpot = null;
            var space = GetWorld3D().DirectSpaceState;
            foreach (var c in ax.ClickSpots.Where(c => !_ctDone.Contains(c) && c.Half == null).OrderBy(c => c.Node.GlobalPosition.DistanceTo(_player.GlobalPosition)).Take(40))
            {
                var n = c.Node.GlobalPosition;
                for (int k = 0; k < 8 && _ctSpot == null; k++)
                {
                    var dir = new Vector3(Mathf.Cos(k * Mathf.Tau / 8), 0, Mathf.Sin(k * Mathf.Tau / 8));
                    var eye = n + dir * Mathf.Min(0.9f, c.Range * Units.BlitzToMeters * 0.5f);
                    var floor = space.IntersectRay(ScpcbD.Core.Ray.Q(eye + Vector3.Up * 0.2f, eye + Vector3.Down * 2.5f, 1));
                    if (floor.Count == 0) continue;
                    var feet = (Vector3)floor["position"];
                    var camAt = feet + Vector3.Up * (bot.Camera.GlobalPosition.Y - bot.GlobalPosition.Y + 0.3f * Units.BlitzToMeters);
                    if (space.IntersectRay(ScpcbD.Core.Ray.Q(camAt, n, 1)).Count > 0) continue;
                    _ctSpot = c; _ctDone.Add(c); _ctTried++;
                    bot.Teleport(feet + Vector3.Up * 0.05f, 0);
                    bot.Room = _facility.RoomAt(bot.GlobalPosition) ?? bot.Room;
                    cb.Hold = true;
                    GD.Print($"mpclicktest: SCP-{c.Owner.Number} spot {c.Node.Name} range {c.Range:0.0}, bot {bot.Camera.GlobalPosition.DistanceTo(n):0.00}m away");
                }
                if (_ctSpot != null) break;
            }
            if (_ctSpot == null) { GD.Print("mpclicktest: no reachable spot left"); _ctTried = 99; }
        }
        if (_ctSpot == null) return;
        var to = _ctSpot.Node.GlobalPosition - bot.Camera.GlobalPosition;
        cb.HoldCmd = new PlayerInput { HasLook = true, Yaw = Mathf.Atan2(-to.X, -to.Z), Pitch = Mathf.Atan2(to.Y, new Vector2(to.X, to.Z).Length()), UsePress = (_frames - 100) % 90 == 40 };
    }
    readonly Dictionary<PlayerController, string> _mpLast = new();
    string _mpLastTargets = "";
    void CoopLog()
    {
        foreach (var p in Players.All)
        {
            string s = $"room {p.Room?.Template.Name ?? "-"} alive {p.KillTimer >= 0} inv [{string.Join(",", p.Inv?.Slots.Where(x => x != null).Select(x => x!.Data.TempName) ?? Enumerable.Empty<string>())}] held {p.Inv?.SelectedItem?.Data.TempName ?? "-"} inj {p.Injuries:0.0} blood {p.Bloodloss:0} infect {p.Infect:0} sanity {p.Sanity:0}" + (p.KillTimer < 0 ? $" death \"{p.DeathMsg}\"" : "");
            if (_mpLast.TryGetValue(p, out var last) && last == s) continue;
            _mpLast[p] = s;
            GD.Print($"mp f={_frames}: player {p.Slot}{(p.IsLocal ? " (local)" : "")} {s}");
        }
        // which player the hostiles are after
        var tally = new Dictionary<string, int>();
        void Count(string who, PlayerController? t) { if (t == null) return; var k = $"{who}->{t.Slot}"; tally[k] = tally.GetValueOrDefault(k) + 1; }
        if (Scp173 != null) Count("173", Scp173.Player);
        if (Scp106 != null) Count("106", Scp106.Player);
        foreach (var h in ScpcbD.World.Npcs.NpcHuman.All) if (!h.IsDead) Count(h.Type.ToString(), h.Player);
        foreach (var m in ScpcbD.World.Npcs.NpcMtf.All) if (!m.IsDead) Count("mtf", m.Player);
        var line = string.Join(" ", tally.OrderBy(k => k.Key).Select(k => $"{k.Key}x{k.Value}"));
        if (line != _mpLastTargets) { _mpLastTargets = line; GD.Print($"mp f={_frames} targets: " + line); }
    }
}

/// <summary>A test player's brain: walks the leader's trail (the path the local player took, so through the doors they
/// opened), stops a step behind them, looks where they look, and catches up by teleport when stuck or left far behind
/// (as convinced Class-D do). Standing mode: stays put, looking about.</summary>
public partial class CoopBot : Node
{
    public PlayerController Bot = null!, Leader = null!;
    public bool Follow = true;
    /// <summary>A test has the controls: send HoldCmd and nothing else.</summary>
    public bool Hold; public PlayerInput HoldCmd;
    static readonly bool PickTest = System.Array.IndexOf(CmdArgs.All, "--mpbotpick") >= 0;
    readonly Queue<Vector3> _trail = new();
    Vector3 _lastCrumb, _lastPos;
    int _stuck, _tick;

    public override void _PhysicsProcess(double delta)
    {
        if (!IsInstanceValid(Bot) || !IsInstanceValid(Leader)) return;
        _tick++;
        var cmd = new PlayerInput { HasLook = true, Yaw = Bot.Rotation.Y, Pitch = 0 };
        if (Bot.KillTimer < 0) { Bot.Cmd = cmd with { HasLook = false }; return; }
        if (Hold) { Bot.Cmd = HoldCmd; return; }
        // --mpbotpick: takes whatever lies within reach (its own inventory, its own focus) and holds the newest
        if (PickTest && _tick % 35 == 0 && Bot.Inv is { } inv && Bot.Inv.WorldItems.Where(it => IsInstanceValid(it) && !it.Data.Picked && it.Visible && it.GlobalPosition.DistanceTo(Bot.GlobalPosition) < 1.8f).OrderBy(it => it.GlobalPosition.DistanceTo(Bot.GlobalPosition)).FirstOrDefault() is { } near)
            using (Players.FocusOn(Bot))
            {
                inv.PickItem(near);
                if (near.Data.Picked) { inv.SelectedItem = near; GD.Print($"mp: player {Bot.Slot} picked up {near.Data.Name}"); }
            }
        if (!Follow)
        {
            cmd.Yaw = Bot.Rotation.Y + 0.004f;   // turns slowly on the spot, looking about
            Bot.Cmd = cmd;
            return;
        }
        var lp = Leader.GlobalPosition;
        if (_trail.Count == 0 || lp.DistanceTo(_lastCrumb) > 0.6f) { _trail.Enqueue(lp); _lastCrumb = lp; while (_trail.Count > 200) _trail.Dequeue(); }
        var me = Bot.GlobalPosition;
        float toLeader = me.DistanceTo(lp);
        float keep = 1.6f + 0.7f * Bot.Slot;
        // catch up: far behind, or stuck against something for 2 s
        if (toLeader > 22f || _stuck > 140)
        {
            var at = _trail.Count > 3 ? _trail.ElementAt(_trail.Count - 3) : lp - Leader.GlobalBasis.Z * -1.2f;
            Bot.Teleport(at - new Vector3(0, 0.3f * Units.BlitzToMeters + 0.05f, 0), Leader.Rotation.Y);
            Bot.Room = Leader.Room;   // rooms are sticky (CB UpdateRooms): a teleport has to say where it went
            _trail.Clear(); _stuck = 0;
            return;
        }
        while (_trail.Count > 0 && (me - _trail.Peek()).Slide(Vector3.Up).Length() < 0.45f) _trail.Dequeue();
        if (toLeader > keep && _trail.Count > 0)
        {
            var to = _trail.Peek() - me; to.Y = 0;
            cmd.Yaw = Mathf.Atan2(-to.X, -to.Z);
            cmd.Move = new Vector2(0, -1);
            cmd.Sprint = toLeader > 6f;
            cmd.CrouchHeld = Leader.Crouch;
            if (me.DistanceTo(_lastPos) < 0.004f) _stuck++; else _stuck = Mathf.Max(0, _stuck - 2);
        }
        else
        {
            _stuck = 0;
            // standing by: look where the leader looks (so they watch SCP-173 together)
            cmd.Yaw = Leader.Rotation.Y;
            cmd.Pitch = Leader.Camera.Rotation.X;
        }
        if (Leader.Crouch != Bot.Crouch) cmd.CrouchToggle = true;
        _lastPos = me;
        Bot.Cmd = cmd;
    }
}

public partial class GameRoot
{
    // --096chase=D[,seconds]: SCP-096 already raging at a waypoint about D Blitz units (straight line) from the player, who
    // stands still (run with --god). Logs its distance every second and how long it takes to reach the player.
    static readonly string? _chaseArg = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--096chase="));
    ScpcbD.World.Npcs.Npc096? _chase096; int _chaseStart; float _chaseStartDist, _chaseBest;
    void Chase096Tick()
    {
        if (_chaseArg == null) return;
        var spec = _chaseArg[11..].Split(',');
        float want = float.Parse(spec[0], System.Globalization.CultureInfo.InvariantCulture);
        int limit = spec.Length > 1 ? int.Parse(spec[1]) : 150;
        var pb = _player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1);
        if (_frames == 60)
        {
            var rng = new System.Random(_chaseArg.GetHashCode());
            var cands = _facility.Waypoints.Where(w => { float d = new Vector2(w.X - pb.X, w.Z - pb.Z).Length(); return d > want && d < want + 25 && w.Y > -10 && w.Y < 30; }).ToList();
            if (cands.Count == 0) { GD.Print("096chase: no waypoint that far"); ScpcbD.Core.FastExit.Quit(GetTree()); return; }
            var at = cands[rng.Next(cands.Count)];
            _chase096 = new ScpcbD.World.Npcs.Npc096 { Name = "SCP-096", Player = _player, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable };
            AddChild(_chase096);
            _chase096.PlaceAt(at + new Vector3(0, 0.3f, 0));
            _chase096.State = 4; _chase096.SetFrameExt(907);
            _events.Scp096 = _chase096;
            _chaseStart = _frames; _chaseStartDist = _chaseBest = at.DistanceTo(pb);
            GD.Print($"096chase: start {_chaseStartDist:0} units away in {_facility.RoomAt(_chase096.GlobalPosition)?.Template.Name ?? "-"}, player in {_facility.PlayerRoom?.Template.Name ?? "-"}");
        }
        if (_chase096 == null || !IsInstanceValid(_chase096)) return;
        float dist = _chase096.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters;
        _chaseBest = Mathf.Min(_chaseBest, dist);
        float secs = (_frames - _chaseStart) / 60f;
        if ((_frames - _chaseStart) % 60 == 0) GD.Print($"096chase t={secs:0}s dist {dist:0.0} room {_facility.RoomAt(_chase096.GlobalPosition)?.Template.Name ?? "-"} state {_chase096.State}");
        if (dist < 2.5f) { GD.Print($"096chase: REACHED in {secs:0.0}s from {_chaseStartDist:0} units"); ScpcbD.Core.FastExit.Quit(GetTree()); }
        else if (secs > limit) { GD.Print($"096chase: GAVE UP after {limit}s, still {dist:0.0} units away (closest {_chaseBest:0.0})"); ScpcbD.Core.FastExit.Quit(GetTree()); }
    }
}
