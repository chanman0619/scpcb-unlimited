using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-069 "Second Chance" (Aelanna). A humanoid cell at Site-06-3 in the article; on site here as a transfer, Light
/// Containment behind a Level 3 door. A padded, furnished cell with no sharp edges, a suicide-watch camera, a request
/// tray through the wall, and an observation desk outside; inside, SCP-069 as "Agent ███", writing letters to his family.
/// User-approved card 2026-12-14: a friendly escort who joins when asked (no charisma check). Left alone with a fresh
/// body (the player not looking at it for a few seconds), the body vanishes and SCP-069 becomes that person: a
/// scientist knows their keypad codes and carries their keycard level, a guard uses their gun. Killed, it crumbles to
/// dust and comes back at the most recent death in the facility, as that person (a green "069" dot on the S-NAV
/// Ultimate). Each identity, after a while, insists on visiting that person's office or locker: a stash. Second Chance
/// (user-approved): if the player dies with SCP-069 close and nobody else about, once per game it becomes D-9341 and play
/// goes on - the inventory stays on the old body, the S-NAV map memory is lost, and SCP-069 is no longer a companion.
/// </summary>
public sealed partial class Scp069 : AnnexModule
{
    public override string Number => "069";
    public override string Title => "Second Chance";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 9f;
    public override float Depth => 10f;
    public override int EntranceKey => 3;   // the user's two-L3 request rule: a humanoid cell behind Level 3

    const float H = 3.0f, CellZ = 4.4f;
    const float SwapLook = 70 * 3, ErrandAfterMin = 70 * 60 * 4, ErrandAfterMax = 70 * 60 * 7, FreshFor = 70 * 60 * 5;
    static readonly Vector3 TableAt = new(-1.6f, 0, 7.4f), TrayAt = new(2.6f, 1.0f, CellZ);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    NpcHuman? _scp;                        // SCP-069's current body
    string _who = "Agent ███";             // whose face it wears
    NpcHuman.Kind _kind = NpcHuman.Kind.Guard;
    int _identities;
    bool _released, _secondUsed, _gone;
    float _swapT, _idT, _errandAt;
    bool _errandDone;
    float _errandT;
    NpcHuman? _lastDead;                   // the most recent death in the facility (not 069's own)
    readonly Dictionary<NpcHuman, float> _deathAt = new();
    float _clock;
    Vector3 _diedAt;
    float _waitRespawn = -1;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(1.2f, 0, CellZ + 1.0f), TableAt + new Vector3(0, 1.0f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("officewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        // ---- the observation post: desk, the cell's camera feed, the request log
        Kit.Light(new Vector3(0, H - 0.15f, 2.0f), new Color(1f, 0.95f, 0.88f), 0.85f, 7);
        Model("desk", new Vector3(-hw + 0.7f, 0, 2.0f), -90, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.4f, 0, 2.0f), 90, 1f, false);
        Doc("Document SCP-069", DocText, new Vector3(-hw + 0.7f, 0.79f, 1.6f));
        Doc("Request Log 069", Requests, new Vector3(-hw + 0.75f, 0.79f, 2.6f));
        // ---- the cell wall: a long window, the door, the request tray
        Partition(new Vector3(-hw, 0, CellZ), new Vector3(hw, 0, CellZ), H, wall,
            new AnnexKit.Hole(0.9f, 2.8f, 1.0f, 2.1f, true),
            new AnnexKit.Hole(hw + 0.9f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(0.9f, 0, CellZ), 0, 3);
        var steel = AnnexMesh.Solid(new Color(0.55f, 0.56f, 0.58f), 0.45f, 0.6f);
        Kit.Box(TrayAt, new Vector3(0.5f, 0.06f, WallT + 0.3f), steel, 1f, false);   // the pass-through tray
        Kit.Box(TrayAt + new Vector3(0, 0.2f, -WallT / 2 - 0.016f), new Vector3(0.5f, 0.34f, 0.02f), AnnexMesh.Solid(new Color(0.3f, 0.31f, 0.33f), 0.5f, 0.6f), 1f, false);
        WallMount(Kit.Plate("REQUESTS\nPAPER ONLY - NO PENS\nNO GLASS, NO CORDS", new Vector3(TrayAt.X, 1.75f, CellZ - WallT / 2 - 0.004f), 180, 0.42f, AnnexPlates.Style.Steel), "069 tray");
        WallMount(Kit.Plate("SUICIDE WATCH\nCONSTANT OBSERVATION", new Vector3(-2.4f, 2.4f, CellZ - WallT / 2 - 0.004f), 180, 0.5f, AnnexPlates.Style.Caution), "069 watch");
        // ---- the cell: padded walls (soft quilted panels), a bed, a round-edged table and chair, letters
        var pad = AnnexMesh.Solid(new Color(0.82f, 0.8f, 0.72f), 1f);
        var seam = AnnexMesh.Solid(new Color(0.68f, 0.66f, 0.58f), 1f);
        float d = Depth;
        for (int i = 0; i < 5; i++)
        {
            float y = 0.35f + i * 0.5f;
            Kit.Box(new Vector3(-hw + 0.04f, y, (CellZ + d) / 2), new Vector3(0.08f, 0.46f, d - CellZ - 0.3f), pad, 1f, false);
            Kit.Box(new Vector3(hw - 0.04f, y, (CellZ + d) / 2), new Vector3(0.08f, 0.46f, d - CellZ - 0.3f), pad, 1f, false);
            Kit.Box(new Vector3(0, y, d - 0.04f), new Vector3(Width - 0.3f, 0.46f, 0.08f), pad, 1f, false);
            Kit.Box(new Vector3(-hw + 0.03f, y + 0.25f, (CellZ + d) / 2), new Vector3(0.07f, 0.03f, d - CellZ - 0.32f), seam, 1f, false);
            Kit.Box(new Vector3(hw - 0.03f, y + 0.25f, (CellZ + d) / 2), new Vector3(0.07f, 0.03f, d - CellZ - 0.32f), seam, 1f, false);
            Kit.Box(new Vector3(0, y + 0.25f, d - 0.03f), new Vector3(Width - 0.32f, 0.03f, 0.07f), seam, 1f, false);
        }
        Kit.Light(new Vector3(0, H - 0.15f, 7.2f), new Color(1f, 0.97f, 0.9f), 0.8f, 7);
        Model("bed", new Vector3(hw - 1.2f, 0, d - 1.3f), 180, true);
        var soft = AnnexMesh.Solid(new Color(0.55f, 0.62f, 0.7f), 0.9f);
        var tbl = new Node3D { Position = TableAt };
        Root.AddChild(tbl);
        AnnexMesh.Cyl(tbl, new Vector3(0, 0.72f, 0), 0.55f, 0.06f, soft, null, 28);   // round foam-edged table
        AnnexMesh.Cyl(tbl, new Vector3(0, 0.36f, 0), 0.12f, 0.7f, soft, null, 16);
        Kit.Collider(TableAt + new Vector3(0, 0.38f, 0), new Vector3(0.9f, 0.76f, 0.9f));
        var paper = AnnexMesh.Solid(new Color(0.94f, 0.93f, 0.88f), 0.95f);
        for (int i = 0; i < 5; i++)
            Kit.Box(TableAt + new Vector3(-0.2f + i * 0.1f, 0.753f + i * 0.005f, 0.05f * (i % 2)), new Vector3(0.21f, 0.001f, 0.29f), paper, 1f, false, null, i * 17 - 30);
        Doc("Letter, unfinished", Letter, TableAt + new Vector3(0.2f, 0.76f, -0.2f));
        // the suicide-watch camera in the corner, its feed on the observation desk
        // (user 2026-12-16: the monitor stood off the desk's end at z 2.9 and the camera looked into the back wall -
        // SecurityCam looks along (-sin yaw, -cos yaw), so from the back-left corner -45 faces the cell, pitched down)
        CamFeed(new Vector3(-hw + 0.3f, H + CamFlush, d - 0.3f), -45, 28, 0, new Vector3(-hw + 0.6f, 0.78f, 2.05f), 90);
        // SCP-069: Agent ███ at the table, writing
        _scp = Human(NpcHuman.Kind.Guard, TableAt + new Vector3(0.7f, 0, 0.2f), YawToward(W(TableAt + new Vector3(0.7f, 0, 0.2f)), W(TableAt)) - RootYawDeg, _who);
        Setup(_scp);
        // at the table, writing
        _scp.Compel(W(TableAt + new Vector3(0.7f, 0, 0.2f)), W(TableAt));
        if (Annex.PhotoMode) _scp.Visible = false;   // plate photo: no assimilated identity (user 2026-12-15)
        _errandAt = Rnd(ErrandAfterMin, ErrandAfterMax);
        NpcHuman.OnDied = OnDied;
    }

    void Setup(NpcHuman n)
    {
        n.DisplayName = _who;
        n.ScpTag = "069";
        // no SCP touches it, and it pays them no mind (user 2026-12-16); people and the player still can
        n.ScpProof = true; n.Fearless = true;
        n.CustomTalk = Talk;
    }

    // ---------------------------------------------------------------- talking

    void Talk()
    {
        if (_scp == null || _scp.IsDead) return;
        var ui = Annex.Current?.Ui;
        string name = _who;
        bool party = _scp.InParty;
        var opts = new List<string>();
        var acts = new List<System.Action>();
        if (!party) { opts.Add("\"Come with me. I could use the help.\""); acts.Add(Join); }
        else
        {
            opts.Add(_scp.PartyWait ? "\"Come with me.\"" : "\"Wait here.\"");
            acts.Add(() => { _scp.PartyWait = !_scp.PartyWait; Say($"{name}: \"{(_scp.PartyWait ? "I'll be right here." : "Right behind you.")}\"", 3); });
            opts.Add("\"Go back to your cell.\""); acts.Add(SendHome);
        }
        if (_kind == NpcHuman.Kind.Clerk && ScpcbD.Game.KeypadUi.AccessCode != "") { opts.Add("\"Do you remember any door codes?\""); acts.Add(() => Say($"{name}: \"Codes? ...{ScpcbD.Game.KeypadUi.AccessCode}. I don't know how I know that. I just do.\"", 6)); }
        opts.Add("\"Who are you?\""); acts.Add(() => Say($"{name}: \"{WhoAmI()}\"", 7));
        opts.Add("\"Never mind.\""); acts.Add(() => { });
        string greet = _identities == 0 ? "\"You shouldn't be in here. ...You're not here to move me, are you? Everybody's running. I heard it.\""
            : $"\"{(party ? "Still with you." : "I know you. I think I know you.")}\"";
        if (ui == null) { if (!party) Join(); return; }
        ui.ShowDialog(name, greet, opts.ToArray(), i => { if (i >= 0 && i < acts.Count && _scp != null && !_scp.IsDead) acts[i](); });
    }

    string WhoAmI() => _identities == 0
        ? "Agent. Site security. I'm writing to my family - I'm always writing to my family. They never write back. They say I can't send them."
        : $"I'm {_who}. I'm... I was somebody else a minute ago, wasn't I? It doesn't matter. I'm {_who} now. I have to be.";

    void Join()
    {
        if (_scp == null) return;
        _released = true;
        _scp.Role = _kind switch { NpcHuman.Kind.Guard => HumanRole.Guard, NpcHuman.Kind.Clerk => HumanRole.Scientist, _ => HumanRole.ClassD };
        _scp.Release();
        _scp.NoGroup = false;
        _scp.JoinParty();
        Say($"{_who}: \"Okay. Okay - I'll come. Don't leave me alone with anything... dead.\"", 5);
        if (Log) GD.Print($"[069] joined as {_who}");
    }

    void SendHome()
    {
        if (_scp == null) return;
        _scp.LeaveParty($"{_who}: \"Alright. I'll be where you found me.\"");
        _scp.Role = HumanRole.None;
        _scp.Compel(W(TableAt + new Vector3(0.7f, 0, 0.2f)), W(TableAt));
        if (Annex.PhotoMode) _scp.Visible = false;   // plate photo: no assimilated identity (user 2026-12-15)
    }

    // ---------------------------------------------------------------- deaths and identities

    void OnDied(NpcHuman h)
    {
        if (h == _scp) { Crumble(); return; }
        if (h.Vanished || h.Role == HumanRole.None && h.ScpTag != "") return;
        _lastDead = h;
        _deathAt[h] = _clock;
        if (_waitRespawn >= 0) _waitRespawn = 70 * 4;   // the next death brings it back
    }

    void Crumble()
    {
        if (_scp == null) return;
        var at = _scp.GlobalPosition;
        bool was = _scp.InParty;
        SayNear(at, $"{_who} doesn't fall like a body falls. It slumps, greys, and pours out of its clothes as fine dust.", 6);
        Sound("SFX\\Interact\\PickItem0.ogg", L(at), 4, 0.6f);
        _scp.LeaveParty();
        _scp.Vanish();
        _scp = null;
        _wasParty = was;
        if (Log) GD.Print("[069] crumbled");
        // back at the most recent death (that isn't already taken), or at the next one
        _waitRespawn = _lastDead != null && GodotObject.IsInstanceValid(_lastDead) && !_lastDead.Vanished ? 70 * 6 : 0;
    }
    bool _wasParty;

    void Respawn()
    {
        _waitRespawn = -1;
        if (_lastDead == null || !GodotObject.IsInstanceValid(_lastDead) || _lastDead.Vanished) { _waitRespawn = 0; return; }
        Become(_lastDead, false);
        if (_wasParty && _scp != null) { _scp.JoinParty(); }
        if (Log) GD.Print($"[069] back as {_who}");
    }

    /// <summary>SCP-069 takes a dead person's place: their body vanishes and it stands there wearing them.</summary>
    void Become(NpcHuman body, bool swapFromLiving)
    {
        var at = body.GlobalPosition;
        float yaw = body.Yaw;
        bool party = _scp?.InParty == true;
        var keepPack = new List<ItemNode>();
        if (_scp != null) { _scp.LeaveParty(); keepPack.AddRange(_scp.Pack); _scp.Pack.Clear(); _scp.Vanish(); }
        _kind = body.Type;
        _who = body.DisplayName;
        int key = body.KeyLevel;
        string skin = body.Skin;
        var pack = body.Pack.ToList(); body.Pack.Clear();
        // the gun the body dropped as it fell
        var gun = Inv.WorldItems.Where(i => GodotObject.IsInstanceValid(i) && !i.Data.Picked && i.Visible && Guns.IsGun(i.Data.TempName) && i.GlobalPosition.DistanceTo(at) < 2.5f)
            .OrderBy(i => i.GlobalPosition.DistanceTo(at)).FirstOrDefault();
        body.Vanish();
        _deathAt.Remove(body);
        if (_lastDead == body) _lastDead = null;
        var n = Human(_kind, L(at), 0, _who);
        n.Yaw = yaw;
        if (skin != "") n.Reskin(skin);
        Setup(n);
        n.KeyLevel = key;
        foreach (var it in pack.Concat(keepPack)) if (GodotObject.IsInstanceValid(it)) n.Stash(it);
        if (gun != null && _kind == NpcHuman.Kind.Guard) { Inv.WorldItems.Remove(gun); n.Stash(gun); n.Carried = gun.Data.TempName; }
        n.Role = _released || party ? (_kind switch { NpcHuman.Kind.Guard => HumanRole.Guard, NpcHuman.Kind.Clerk => HumanRole.Scientist, _ => HumanRole.ClassD }) : HumanRole.None;
        _scp = n;
        _identities++;
        _idT = 0; _errandDone = false; _errandAt = Rnd(ErrandAfterMin, ErrandAfterMax);
        if (party) n.JoinParty();
        if (Log) GD.Print($"[069] became {_who} ({_kind}, key {key}, gun {gun != null})");
    }

    /// <summary>Left alone with a fresh body: the player hasn't had SCP-069 in view for a few seconds.</summary>
    void TickSwap(float ft)
    {
        if (_scp == null || _scp.IsDead) return;
        var me = _scp.GlobalPosition;
        // plain loop, no LINQ: this runs every tick for the whole game (allocation hunt 2026-12-16)
        NpcHuman? body = null; float bestD = 7;
        foreach (var (b, at) in _deathAt)
        {
            if (_clock - at >= FreshFor || !GodotObject.IsInstanceValid(b) || !b.IsDead || b.Vanished) continue;
            float d = b.GlobalPosition.DistanceTo(me);
            if (d < bestD) { bestD = d; body = b; }
        }
        if (body == null) { _swapT = 0; return; }
        bool seen = Sees(L(me + Vector3.Up * 1.0f), 25) || Sees(L(body.GlobalPosition + Vector3.Up * 0.3f), 25);
        if (seen) { _swapT = 0; return; }
        if ((_swapT += ft) < SwapLook) return;
        _swapT = 0;
        var name = body.DisplayName;
        Become(body, true);
        SayNear(_scp!.GlobalPosition, $"When you look back, the body is gone. {name} is standing where it lay, brushing themselves down.", 6, 20);
    }

    // ---------------------------------------------------------------- the errand: "their" office or locker

    void TickErrand(float ft)
    {
        // couldn't get there (a door above its card, no route): it gives up after a while
        if (_scp != null && _scp.Errand != null && (_errandT += ft) > 70 * 90)
        {
            _scp.Errand = null; _scp.ErrandDone = null;
            Say($"{_who}: \"...I can't get through. Never mind. It's fine. It's fine.\"", 5);
        }
        if (_scp == null || _scp.IsDead || _identities == 0 || _errandDone || !_scp.InParty || _scp.Errand != null) return;
        if ((_idT += ft) < _errandAt) return;
        _errandDone = true;
        var rooms = Population.ReachableRooms(_scp);
        bool Wants(string r) => _kind switch
        {
            NpcHuman.Kind.Clerk => r.Contains("office") || r.Contains("lab") || r.Contains("test"),
            NpcHuman.Kind.Guard => r.Contains("checkpoint") || r.Contains("sl") || r.Contains("store") || r.Contains("lockroom"),
            _ => r.Contains("start") || r.Contains("storage") || r.Contains("closets"),
        };
        var pick = rooms.Where(kv => Wants(kv.Key.Template.Name) && kv.Value.cost > 8).OrderBy(kv => kv.Value.cost).Select(kv => (Vector3?)kv.Value.at).FirstOrDefault()
            ?? rooms.Where(kv => kv.Value.cost > 8).OrderBy(kv => kv.Value.cost).Select(kv => (Vector3?)kv.Value.at).FirstOrDefault();
        // nothing reachable on the CB map (the --annex test wing): the nearest other annex room will do
        pick ??= A.Modules.Where(m => m != this).Select(m => (Vector3?)m.W(new Vector3(0, 0, 2.0f)))
            .OrderBy(p => p!.Value.DistanceTo(_scp.GlobalPosition)).FirstOrDefault();
        if (pick is not { } at) return;
        string what = _kind == NpcHuman.Kind.Guard ? "my locker" : _kind == NpcHuman.Kind.Clerk ? "my office" : "my bunk";
        Say($"{_who}: \"Wait - I need to stop by {what}. I don't know why. I need to. It's important.\"", 6);
        _scp.PartyWait = false;
        _scp.Errand = at; _errandT = 0;
        _scp.ErrandDone = Stash;
        if (Log) GD.Print($"[069] errand to {L(at)}");
    }

    void Stash()
    {
        if (_scp == null) return;
        var at = _scp.GlobalPosition + _scp.GlobalBasis.Z * -0.6f + Vector3.Up * 0.3f;
        var b = ToBlitz(at);
        void Spawn(string name, string temp) => Facility.SpawnItem(name, temp, b.X + Rnd(-0.6f, 0.6f), b.Y, b.Z + Rnd(-0.6f, 0.6f));
        switch (_kind)
        {
            case NpcHuman.Kind.Guard: Spawn(Guns.MagName, Guns.Mag); Spawn("Ballistic Vest", "vest"); break;
            case NpcHuman.Kind.Clerk: var (kn, kt) = KeyLoot(Mathf.Max(2, _scp.KeyLevel), Rng); Spawn(kn, kt); Spawn("First Aid Kit", "firstaid"); break;
            default: Spawn("First Aid Kit", "firstaid"); Spawn("9V Battery", "bat"); break;
        }
        string letter = $"Note to self, in {_who}'s handwriting\n\nIf anything happens, the spare kit is in here. Don't tell anyone.\n\n- {_who}";
        AnnexItems.Doc($"Note, {_who}", letter);
        Facility.SpawnItem($"Note, {_who}", "adoc", b.X, b.Y, b.Z);
        Say($"{_who} goes straight to a loose panel like they've done it a hundred times, and pulls out a little stash. \"Here. Take it. They'd want someone to.\"", 7);
    }

    // ---------------------------------------------------------------- Second Chance

    void TickSecondChance()
    {
        if (_secondUsed || _scp == null || _scp.IsDead || Player.KillTimer >= 0) return;
        if (Player.KillTimer > -60) { _diedAt = Player.GlobalPosition; return; }   // where it happened
        if (Player.KillTimer > -250) return;                                        // let the death play
        if (_scp.GlobalPosition.DistanceTo(_diedAt) > 12) return;
        bool alone = !NpcHuman.All.Any(h => GodotObject.IsInstanceValid(h) && h != _scp && !h.IsDead && h.Visible && h.GlobalPosition.DistanceTo(_diedAt) < 15);
        if (!alone) return;
        _secondUsed = true;
        // the old body stays where it fell, everything you carried on it
        var corpse = Corpse(NpcHuman.Kind.ClassD, L(_diedAt), Player.YawDeg, "D-9341");
        for (int i = 0; i < Inv.Slots.Length; i++)
            if (Inv.Slots[i] is { } it) { Inv.Slots[i] = null; it.Data.Picked = true; it.Visible = false; corpse.Stash(it); }
        Inv.SelectedItem = null;
        // you stand up where SCP-069 was
        var at = _scp.GlobalPosition;
        float yaw = _scp.Yaw;
        _scp.LeaveParty(); _scp.Vanish(); _scp = null; _gone = true;
        Player.Revive();
        AnnexEffects.CureAll(Player);
        Player.Teleport(at + Vector3.Up * 0.05f, Mathf.DegToRad(yaw));
        var mf = Facility.MapFound;
        for (int x = 0; x < mf.GetLength(0); x++) for (int z = 0; z < mf.GetLength(1); z++) mf[x, z] = false;
        Say("You open your eyes. Your hands are wrong for a moment - then they're yours. A few metres away lies a body in an orange jumpsuit with your number on it. You don't remember the way you came.", 9);
        if (Log) GD.Print("[069] second chance used");
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        _clock += ft;
        if (_gone) return;
        if (_waitRespawn > 0 && (_waitRespawn -= ft) <= 0) Respawn();
        // sub-timers: SCP-069 cost a steady ~0.5 ms/tick in the 2026-12-16 playtest without an obvious cause
        long __t = Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        TickSwap(ft);
        if (__t != 0) { Prof.Add("(069 swap)", __t); __t = System.Diagnostics.Stopwatch.GetTimestamp(); }
        TickErrand(ft);
        if (__t != 0) { Prof.Add("(069 errand)", __t); __t = System.Diagnostics.Stopwatch.GetTimestamp(); }
        TickSecondChance();
        if (__t != 0) Prof.Add("(069 second)", __t);
        // out of the group (sent home, or it lost the player): no brain of its own - it walks back to its cell
        if (_scp != null && !_scp.IsDead && !_scp.InParty)
        {
            if (_scp.Role != HumanRole.None) { _scp.Role = HumanRole.None; _scp.Release(); }
            if (_scp.CompelAt == null && InsideLocal(L(_scp.GlobalPosition), 3)) _scp.Compel(W(TableAt + new Vector3(0.7f, 0, 0.2f)), W(TableAt));
        }
    }

    public override string Describe() => $"who {_who} ({_kind}) ids {_identities} party {_scp?.InParty} swap {_swapT / 70:0.0} errand {_idT / 70:0}/{_errandAt / 70:0}s wait {_waitRespawn / 70:0.0} second {(_secondUsed ? "used" : "ready")}";

    public override void Test(string arg)
    {
        void Here() => Player.Teleport(W(new Vector3(1.6f, 1.4f, CellZ + 1.4f)), Mathf.DegToRad(RootYawDeg + 180));
        switch (arg)
        {
            case "join": Here(); Join(); break;
            case "far":   // joined, then the player put 30-40 m off (with --partylog: does it catch up?)
                Here(); Join();
                if (_scp != null && Population.WaypointsNear(_scp, _scp.GlobalPosition, 44).Where(w => { float d = w.G3.DistanceTo(_scp.GlobalPosition); return d > 30 && d < 44 && w.Door == null; }).FirstOrDefault() is { } fw)
                { Player.Teleport(fw.G3 + Vector3.Up * 0.1f, 0); GD.Print($"[069] test far: player put {fw.G3.DistanceTo(_scp.GlobalPosition):0} m off"); }
                else GD.Print("[069] test far: no waypoint 30-44 m off");
                break;
            // SCP-049 let loose beside SCP-069 and a guard: the guard dies, 069 is left alone (user 2026-12-16)
            case "scp":
                {
                    var at = TableAt + new Vector3(0.7f, 0, 0.2f);
                    var guard = Human(NpcHuman.Kind.Guard, at + new Vector3(-1.4f, 0, -0.6f), 0, "TestGuard");
                    guard.Role = HumanRole.Guard;
                    var e = ScpcbD.Game.Events.EventSystem.Current!;
                    e.Spawn049Public(ToBlitz(W(at + new Vector3(-0.6f, 0.7f, -1.0f))));
                    Player.Teleport(W(new Vector3(0, 0.05f, 1.0f)), Mathf.DegToRad(RootYawDeg + 180));
                    var body = _scp;
                    // an annex SCP's harm, straight at it, inside SCP code
                    bool seen;
                    using (NpcHuman.ScpScope()) { body?.Hurt(500); body?.Die(); seen = NpcHuman.All.Contains(body!); }
                    GD.Print($"069 scp: after direct harm dead {body?.IsDead} | visible to SCP code {seen} | guard visible {NpcHuman.All.Contains(guard)}");
                    Root.GetTree().CreateTimer(25.0).Timeout += () => GD.Print($"069 scp: 25 s later - 069 dead {body?.IsDead} valid {GodotObject.IsInstanceValid(body)}, guard dead {guard?.IsDead}");
                    break;
                }
            // standing at the observation desk, looking at the camera feed (monitor placement check)
            case "monitor": Player.Teleport(W(new Vector3(-Width / 2 + 1.75f, 0.05f, 2.05f)), Mathf.DegToRad(RootYawDeg + 90)); Player.PitchDeg = 28; break;
            case "swap":
                Here(); Join();
                var victim = Human(NpcHuman.Kind.Clerk, new Vector3(-2.6f, 0, CellZ + 1.2f), 0, "Dr. Anders");
                victim.Role = HumanRole.Scientist; victim.KeyLevel = 3;
                victim.Die();
                Player.Teleport(W(new Vector3(0.9f, 1.4f, 1.2f)), Mathf.DegToRad(RootYawDeg));   // out of the cell, looking away
                break;
            case "crumble":
                Here(); Join();
                var g = Human(NpcHuman.Kind.Guard, new Vector3(-1.6f, 0, 2.0f), 0, "Guard Okafor");
                g.Role = HumanRole.Guard; g.Die();
                Root.GetTree().CreateTimer(1.0).Timeout += () => _scp?.Die();
                break;
            case "second":
                Here(); Join();
                Root.GetTree().CreateTimer(1.5).Timeout += () => Player.Kill("Test death (069 second chance).");
                break;
            case "stash": Here(); Join(); Root.GetTree().CreateTimer(1.0).Timeout += Stash; break;
            case "errand":
                Here(); Join();
                var v = Human(NpcHuman.Kind.Clerk, new Vector3(-2.6f, 0, CellZ + 1.2f), 0, "Dr. Anders");
                v.Role = HumanRole.Scientist; v.Die();
                Become(v, true);
                _errandAt = 70 * 2;
                break;
        }
        GD.Print($"[069] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-069

Object Class: Euclid

Special Containment Procedures: SCP-069 is kept in a padded humanoid containment cell, furnished, with no sharp edges or cords. It is under constant observation (suicide watch). Requests are passed through the tray; paper is permitted, pens are not. No corpse, human or animal, is to be brought within the cell block.

Should SCP-069 be killed, personnel are to identify the most recent human death on site at once: SCP-069 will be found there.

Description: SCP-069 is a humanoid entity which takes on the appearance, memories and skills of the most recently deceased human in its vicinity; the body of that person is not recovered. SCP-069 is not hostile, and believes itself to be the person it has replaced.

When killed, SCP-069 disintegrates into a fine grey powder and re-forms at the location of the most recent human death, in that person's likeness. Its current identity is that of a Foundation security agent (name redacted at the request of his family), who died on site during the incident that led to SCP-069's recovery.

Addendum: SCP-069 has been observed to fulfil small obligations of the people it replaces - visiting their workplaces, finishing their letters.";

    const string Requests = @"Request Log - SCP-069

Mon: more paper. GRANTED.
Tue: a pen. DENIED (paper only, see procedures). Subject wrote in pencil stubs it saved from Mon.
Wed: to post letters to his wife and daughter. DENIED. Letters filed (box 069-L, 212 items).
Thu: to be told whether they wrote back. No response given.
Fri: more paper. GRANTED.

Note from the observer: he asked me today if I thought he was real. I told him I didn't know. He said ""Neither do I. But they're real, and they think I'm dead."" I'm requesting a transfer.";

    const string Letter = @"[In careful pencil, rubbed out and rewritten in places.]

Dear Ellie, dear Sam,

They tell me I can't send these, so I suppose you won't read this one either. I'm well. The food is fine. The room is soft - everything is soft here, so I can't get hurt.

Sam, I know I promised I'd be home for your birthday. I'm going to keep that promise, I just don't know which

[The rest of the line is rubbed out so hard the paper has worn through.]";
}
