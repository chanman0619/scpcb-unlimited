using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-084 "Static Tower" (Dr Gears). Euclid. The tower itself is off-site and unreachable (entry to its active area
/// needs two O5s): Site-19 keeps the Signal Analysis room where its transmissions are catalogued "by autonomous
/// systems" (Log 084-A4) - receiver racks, reel-to-reel decks logging, the sentries' roll-call board - and a glass
/// cell holding SCP-084-1, a resident extracted from the town inside the active area (one of its 343).
/// User-approved card 2026-12-17: the Radio Transceiver gets a sixth channel, the tower's broadcasts (numbers,
/// voices, the roll call - and sometimes a garbled pointer to a nearby SCP, not always right). 084-1, freed from
/// his cell (Level 4), follows the player; he can't stay dead - he flickers back about 5 s after dying, the wounds
/// closing (the article's "flicker"). Every few minutes the space around him jitters: he loops back to where he was
/// seconds before, anyone right against him takes the "overlap" damage, and nearby electronics turn to garbage.
/// </summary>
public sealed class Scp084 : AnnexModule
{
    public override string Number => "084";
    public override string Title => "Static Tower";
    public override string Zone => "EZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 12f;
    public override float Depth => 12f;
    public override int EntranceKey => 4;

    const float H = 3.2f, CellZ = 8.0f;
    static readonly Vector3 CellDoorAt = new(3.6f, 0, CellZ), ResidentAt = new(-1.5f, 0, 10.3f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    enum S { Cell, Follow, Wait, Down }
    S _s = S.Cell, _before = S.Cell;
    NpcHuman? _r;
    DoorNode _cellDoor = null!;
    float _testLoop, _hp = 100, _downT, _flickT, _flickOn, _lostT, _reelT, _histT, _bcastGap, _loopAt = -1;
    readonly Queue<Vector3> _hist = new();
    readonly List<Node3D> _reels = new();
    readonly List<MeshInstance3D> _meters = new();
    readonly List<string> _q = new();
    string _lastHint = "";

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(1.6f, 0, 5.8f), new Vector3(-Width / 2 + 0.3f, 1.2f, 3.2f));

    public override void Build()
    {
        float hw = Width / 2;
        _s = S.Cell; _hp = 100; _flickT = 70 * Rnd(150, 270); _flickOn = 0; _q.Clear(); _reels.Clear(); _meters.Clear(); _hist.Clear();
        Shell(AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("officewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        var white = AnnexKit.Mat("officewall.jpg");
        Kit.Light(new Vector3(0, H - 0.2f, 2.6f), new Color(0.95f, 0.97f, 1f), 0.8f, 8);
        Kit.Light(new Vector3(0, H - 0.2f, 6.0f), new Color(0.95f, 0.97f, 1f), 0.7f, 8);
        Kit.Light(new Vector3(-1.5f, H - 0.2f, 10.0f), new Color(1f, 0.95f, 0.85f), 0.85f, 7);

        // the receiver bank (west wall) and the logging decks (east wall)
        for (int k = 0; k < 5; k++)
        {
            var rk = Model("receiver084", new Vector3(-hw + 0.27f, 0, 1.6f + k * 0.66f), -90, true);
            for (int m = 0; m < 4; m++) if (rk.FindChild($"Meter{m}", true, false) is MeshInstance3D mi) _meters.Add(mi);
        }
        for (int k = 0; k < 3; k++)
        {
            var dk = Model("reel084", new Vector3(hw - 0.25f, 0, 1.8f + k * 0.68f), 90, true);
            foreach (var n in new[] { "ReelL", "ReelR" }) if (dk.FindChild(n, true, false) is Node3D pv) _reels.Add(pv);
        }
        // the analyst's desk: the catalogue printout, the documents, a spare transceiver to listen in
        Model("desk", new Vector3(0.6f, 0, 4.2f), 180, true);
        Model("chair048", new Vector3(0.6f, 0, 4.9f), 0, true);   // on the drawers' side, facing the desk
        Doc("Document SCP-084", DocText, new Vector3(0.2f, 0.79f, 4.3f));
        Doc("Log 084-A4 (excerpt)", LogText, new Vector3(0.9f, 0.79f, 4.35f));
        Item("Radio Transceiver", "radio", new Vector3(1.3f, 0.79f, 4.15f));
        WallMount(Kit.Plate("SIGNAL ANALYSIS 084\nCATALOGUING: AUTONOMOUS\nNO PERSONAL RADIOS", new Vector3(-hw + 0.004f, 2.55f, 3.0f), 90, 0.8f, AnnexPlates.Style.Steel), "084 analysis");
        WallMount(Kit.Plate("SENTRY ROLL-CALL  084-AA\nPOST 1   ANSWERED\nPOST 2   ANSWERED\nPOST 3   ANSWERED\nPOST 4   NO ANSWER\nFULL RECALL ORDERED", new Vector3(hw - 0.004f, 1.75f, 5.4f), 270, 0.9f, AnnexPlates.Style.White), "084 rollcall");
        WallMount(Kit.Plate("ENTRY TO ACTIVE AREA:\nWRITTEN + VOCAL CONSENT\nOF TWO (2) O5 MEMBERS", new Vector3(hw - 0.004f, 2.6f, 5.4f), 270, 0.75f, AnnexPlates.Style.Danger), "084 o5");

        // the glass cell across the back of the room
        Partition(new Vector3(-hw, 0, CellZ), new Vector3(hw, 0, CellZ), H, white,
            new AnnexKit.Hole(0.6f, 6.0f, 0.9f, 2.3f, true),
            new AnnexKit.Hole(CellDoorAt.X + hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        _cellDoor = Door(CellDoorAt, 0, keycard: 4);
        Kit.Plate("CONTAINMENT 084-1\nEXTRACTED RESIDENT\nDO NOT DISCUSS THE DATE", new Vector3(CellDoorAt.X - 2.0f, 2.6f, CellZ - WallT / 2 - 0.008f), 180, 0.65f, AnnexPlates.Style.Caution);
        Model("bed", new Vector3(-4.6f, 0, 10.9f), 0, true);
        Model("desk", new Vector3(0.6f, 0, Depth - 0.5f), 0, true);
        Model("chair048", new Vector3(0.6f, 0, Depth - 1.2f), 180, true);   // facing the desk
        // the tally he keeps on the wall (the town's fixed head count)
        WallMount(Kit.Plate("343  343  343  343\n343  343  343", new Vector3(-hw + 0.004f, 1.6f, 10.6f), 90, 0.6f, AnnexPlates.Style.White), "084 tally");

        // SCP-084-1 (not in the label photo: the photo is of the tower's receivers)
        if (!Annex.PhotoMode)
        {
            var r = Human(NpcHuman.Kind.ClassD, ResidentAt, 180, "SCP-084-1");
            r.Reskin("civ007.jpg");   // ordinary clothes from the town
            r.DisplayName = "SCP-084-1";
            r.ScpTag = "084";
            r.NoGroup = true;
            r.State = 99;
            r.AnimByMotion = true;
            r.CustomTalk = Talk;
            r.DamageHook = Damage;
            _r = r;
        }
        Radio.TowerClip = NextClip;
        Radio.TowerBed = AnnexMesh.AssetPath("static084.wav");
        Radio.TowerText = "        ...  084  ...        ";
    }

    bool Here => _r != null && GodotObject.IsInstanceValid(_r) && !_r.Vanished;
    Vector3 Me => _r!.GlobalPosition;

    // ------------------------------------------------------------------ the broadcasts

    string? NextClip()
    {
        if (_q.Count == 0)
        {
            if (_bcastGap > 0) return null;
            Compose();
        }
        var c = _q[0];
        _q.RemoveAt(0);
        if (_q.Count == 0) _bcastGap = 70 * Rnd(5, 12);
        return AnnexMesh.AssetPath($"tower084_{c}.wav");
    }

    void Digits(string s) { foreach (char ch in s) if (char.IsDigit(ch)) _q.Add("d" + ch); }

    void Compose()
    {
        int roll = Rand(0, 99);
        if (roll < 30 && Hint() is { } h)
        {
            _q.Add("item"); Digits(h.num); _q.Add(h.dir); _q.Add(h.near ? "near" : "far"); _q.Add("end");
            Radio.TowerText = $"   ITEM {string.Join(" ", h.num.ToCharArray())} .. {h.dir.ToUpper()} .. {(h.near ? "NEAR" : "FAR")}   ";
            _lastHint = $"{h.num} {h.dir} {(h.near ? "near" : "far")}{(h.lie ? " (false)" : "")}";
            if (Log) GD.Print($"[084] hint {_lastHint}");
            return;
        }
        if (roll < 62)
        {
            string a = Rand(10000, 99999).ToString(), b = Rand(10000, 99999).ToString();
            _q.Add("attn"); Digits(a); Digits(b); Digits(a); _q.Add("end");
            Radio.TowerText = $"   {a}  {b}  {a}   ";
            return;
        }
        if (roll < 80) { _q.Add("rollcall"); _q.Add("sentry"); _q.Add("noanswer"); Radio.TowerText = "   ROLL CALL ... POST 4 ... NO ANSWER   "; return; }
        var one = new[] { "count", "sameday", "field", "dontcome", "hearyou" }[Rand(0, 4)];
        _q.Add(one);
        Radio.TowerText = one switch
        {
            "count" => "   343 . 343 . 343   ",
            "sameday" => "   STILL THE SAME DAY   ",
            "field" => "   THE TOWER IS IN THE FIELD   ",
            "dontcome" => "   DO NOT COME IN   ",
            _ => "   WE CAN HEAR YOU   ",
        };
    }

    /// <summary>The nearest other SCP's room to the player, as the tower says it: the number, the compass direction
    /// (north = up on the S-NAV and maps) and near (under 35 m) or far. One time in three it is wrong.</summary>
    (string num, string dir, bool near, bool lie)? Hint()
    {
        var p = Player.GlobalPosition;
        var all = A.Modules.Where(m => m != this && m.Root != null && GodotObject.IsInstanceValid(m.Root) && m.Root.IsInsideTree())
            .OrderBy(m => m.Root.GlobalPosition.DistanceSquaredTo(p)).Take(4).ToList();
        if (all.Count == 0) return null;
        bool lie = Rand(0, 2) == 0;
        var t = lie && all.Count > 1 ? all[Rand(1, all.Count - 1)] : all[0];
        var d = t.Root.GlobalPosition - p;
        string dir = Mathf.Abs(d.X) > Mathf.Abs(d.Z) ? (d.X > 0 ? "east" : "west") : (d.Z < 0 ? "north" : "south");
        if (lie && Rand(0, 1) == 0) dir = dir switch { "east" => "west", "west" => "east", "north" => "south", _ => "north" };
        return (t.Number, dir, new Vector2(d.X, d.Z).Length() < 35, lie);
    }

    // ------------------------------------------------------------------ talking to 084-1 (his words arrive late)

    void Talk()
    {
        if (!Here || _s == S.Down) return;
        var opts = new List<string> { "Who are you?", "What is the tower?" };
        if (_s == S.Follow) opts.Add("Wait here.");
        else if (_cellDoor.Open || _s == S.Wait) opts.Add("Come with me.");
        opts.Add("Goodbye.");
        A.Ui.ShowDialog("SCP-084-1", "A tidy, polite man in an old-fashioned shirt. His lips move a moment before you hear him: \"...afternoon. Is it still the afternoon? It always is, for me.\"", opts.ToArray(), k =>
        {
            switch (opts[k])
            {
                case "Who are you?":
                    A.Ui.ShowDialog("SCP-084-1", "\"I keep the hardware store on the square. Kept. There's three hundred and forty-three of us, never more, never less. Nobody's had a birthday in... I couldn't tell you. They brought me out in a truck. The others are still waiting for the bus.\"", new[] { "Back" }, _ => Talk());
                    break;
                case "What is the tower?":
                    A.Ui.ShowDialog("SCP-084-1", "\"The tower's in the field. You walk to it and it's still in the field. It talks all day and all night. Your people listen to it on those machines.\" He nods at the receivers. \"It talks about you too, you know. Where things are. It isn't always right.\"", new[] { "Back" }, _ => Talk());
                    break;
                case "Come with me.":
                    Follow();
                    A.Ui.CloseDialog();
                    break;
                case "Wait here.":
                    _s = S.Wait;
                    Say("\"I'll wait. I'm good at waiting.\" The words reach you a second after his mouth stops.", 4);
                    A.Ui.CloseDialog();
                    break;
                default: A.Ui.CloseDialog(); break;
            }
        });
    }

    void Follow()
    {
        _s = S.Follow; _lostT = 0;
        Say("\"Out? All right. If I go funny, don't stand too close.\" His voice catches up with him a moment later.", 5);
        if (Log) GD.Print("[084] following");
    }

    // ------------------------------------------------------------------ dying, and not staying dead

    bool Damage(float dmg, NpcHuman? from, bool byPlayer)
    {
        if (_s == S.Down) return true;
        _hp -= dmg;
        if (_hp <= 0) GoDown();
        return true;
    }

    void GoDown()
    {
        if (_r == null) return;
        if (!_r.IsDead) { _r.Undying = false; _r.Die(); }
        if (_s != S.Down) _before = _s;
        _s = S.Down; _downT = 70 * 5;
        if (Log) GD.Print("[084] down");
    }

    void Revive()
    {
        var r = _r!;
        r.IsDead = false; r.Health = 100; _hp = 100;
        r.SetFrame(210);
        _s = _before == S.Down ? S.Wait : _before;
        Sfx.Play3D(r, AnnexMesh.AssetPath("flicker084.wav"), 10, 0.8f);
        SayNear(r, "He flickers - and is standing again where he fell, the wound folding shut as though it had never been.", 5);
        if (Log) GD.Print($"[084] revived -> {_s}");
    }

    // ------------------------------------------------------------------ the tick

    public override void Tick(float ft)
    {
        // the room's machines: reels turn, meters twitch with the tower's signal
        foreach (var pv in _reels) if (GodotObject.IsInstanceValid(pv)) pv.RotateObjectLocal(Vector3.Back, 0.03f * ft * (_reels.IndexOf(pv) % 2 == 0 ? 1 : 1.6f));
        if (PlayerInside)
        {
            foreach (var mi in _meters)
                if (Rand(0, 6) == 0 && mi.MaterialOverride is StandardMaterial3D sm) sm.EmissionEnergyMultiplier = Rnd(0.6f, 1.8f);
                else if (mi.MaterialOverride == null && mi.GetActiveMaterial(0) is StandardMaterial3D am) mi.MaterialOverride = (StandardMaterial3D)am.Duplicate();
            if ((_reelT -= ft) <= 0) { _reelT = 70 * 4; Sound(AnnexMesh.AssetPath("reel084.wav"), new Vector3(Width / 2 - 0.6f, 1.0f, 2.5f), 5, 0.5f); }
        }
        if (_bcastGap > 0) _bcastGap -= ft;
        if (_testLoop > 0 && (_testLoop -= ft) <= 0 && Here) { LoopToPlayer(); GD.Print($"[084] after loop: {Describe()} player {L(Player.GlobalPosition).ToString("0.0")}"); }
        if (!Here) return;
        var r = _r!;
        if (Annex.PhotoMode) { Stand(r); return; }
        if (r.IsDead && _s != S.Down) GoDown();   // killed by something that went round the damage hook
        if (_s == S.Down)
        {
            r.Animate(1, 19, 0.3f, false);
            if ((_downT -= ft) <= 0) Revive();
            return;
        }
        Flicker(ft);
        if ((_histT -= ft) <= 0) { _histT = 70; _hist.Enqueue(Me); while (_hist.Count > 10) _hist.Dequeue(); }
        var p = Player.GlobalPosition;
        switch (_s)
        {
            case S.Cell:
            case S.Wait:
                Stand(r);
                if (p.DistanceTo(Me) < 6) TurnTo(r, p, 0.06f);
                break;
            case S.Follow:
                float dist = Flat(p, Me);
                if (dist > 2.0f) Walk(r, p, dist > 6 ? 0.03f : 0.02f); else { Stand(r); TurnTo(r, p, 0.1f); }
                _lostT = dist > 14 ? _lostT + ft : 0;
                if (_lostT > 70 * 12 || dist > 30) LoopToPlayer();
                break;
        }
    }

    /// <summary>Left behind too long: he "loops" - repeats the last few seconds and comes out of it somewhere else,
    /// a couple of metres behind the player (Log 084-A4: looping, sometimes with teleportation).</summary>
    void LoopToPlayer()
    {
        var r = _r!;
        var fwd = -Player.GlobalBasis.Z; fwd.Y = 0; fwd = fwd.Normalized();   // -Z is where the player looks: he turns up behind them
        var side = new Vector3(-fwd.Z, 0, fwd.X);
        float above = Me.Y - AnnexWorld.Floor(A, Me + Vector3.Up * 0.3f);   // his origin's height over the floor
        var pp = Player.GlobalPosition;
        float ground = AnnexWorld.Floor(A, pp);
        var at = pp;
        // the first spot behind the player with clear floor at the player's level (not on a desk, not past a wall)
        foreach (var off in new[] { -fwd * 2.0f, -fwd * 1.8f + side * 1.0f, -fwd * 1.8f - side * 1.0f, -fwd * 1.2f, side * 1.3f, -side * 1.3f })
        {
            var c = pp + off;
            if (Mathf.Abs(AnnexWorld.Floor(A, c with { Y = ground + 0.2f }) - ground) < 0.15f && !Blocked(pp, c)) { at = c; break; }
        }
        r.GlobalPosition = at with { Y = ground + above };
        _lostT = 0; _hist.Clear();
        Sfx.Play3D(r, AnnexMesh.AssetPath("flicker084.wav"), 10, 0.7f);
        Say("Static crawls across your vision. When it clears, SCP-084-1 is right behind you, looking embarrassed.", 4);
        if (Log) GD.Print("[084] looped to the player");
    }

    bool Blocked(Vector3 a, Vector3 b)
    {
        var q = PhysicsRayQueryParameters3D.Create(a with { Y = a.Y + 0.2f }, b with { Y = a.Y + 0.2f }, 1 | DoorNode.DoorLayer);
        return A.GetWorld3D().DirectSpaceState.IntersectRay(q).Count > 0;
    }

    void Flicker(float ft)
    {
        var r = _r!;
        if (_flickOn > 0)
        {
            _flickOn -= ft;
            r.Visible = _flickOn <= 0 || Rand(0, 3) != 0;
            if (Player.GlobalPosition.DistanceTo(Me) < 8) Electronics.Set(0.9f);   // the S-NAV and radio garbage
            if (_loopAt >= 0 && _flickOn < _loopAt && _hist.Count > 0)
            {
                // he snaps back to where he was several seconds ago
                var old = _hist.Peek();
                if (_s == S.Follow) r.GlobalPosition = old;
                _loopAt = -1;
                Overlap();
            }
            if (_flickOn <= 0) r.Visible = true;
            return;
        }
        if ((_flickT -= ft) > 0) return;
        _flickT = 70 * Rnd(150, 270);
        _flickOn = 70 * 3; _loopAt = 70 * 1.5f;
        Sfx.Play3D(r, AnnexMesh.AssetPath("flicker084.wav"), 12, 1f);
        SayNear(r, "SCP-084-1 stutters like a bad picture - there are two of him for an instant, then one, a few steps from where he was.", 5, 5);
        Overlap();
        if (Log) GD.Print("[084] flicker");
    }

    /// <summary>The overlap: anything sharing his space when it jitters is cut from the inside.</summary>
    void Overlap()
    {
        var me = Me;
        if (Player.KillTimer >= 0 && Player.GlobalPosition.DistanceTo(me + Vector3.Up * 0.6f) < 1.1f)
        {
            Player.Injuries += 0.35f;
            Say("For an instant part of him is where you are. It feels like being cut from the inside.", 4);
            if (Player.Injuries > 3.9f) Player.Kill("Subject D-9341's tissues were found partially fused with an unknown second body. Cause of death matches the \"overlap\" injuries described in Log 084-A4.", DeathKind.Default, Me);
        }
        foreach (var h in A.Humans)
            if (h != _r && GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(me) < 0.9f) h.Hurt(35);
    }

    // ------------------------------------------------------------------ moving him

    void Walk(NpcHuman n, Vector3 goal, float speed)
    {
        if (!n.PuppetWalk(goal)) { Stand(n); return; }
        n.ExtraMove = speed;   // (the walk or run is picked from how far he really moves: AnimByMotion)
    }

    static void Stand(NpcHuman n) { }   // standing still shows the idle by itself (AnimByMotion)

    static void TurnTo(NpcHuman n, Vector3 at, float w)
    {
        var me = n.GlobalPosition;
        n.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(n.Yaw), Mathf.Atan2(-(at.X - me.X), -(at.Z - me.Z)), w));
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    public override string Describe() => !Here ? "none" : $"{_s} hp {_hp:0} flick {_flickT / 70:0}s at {L(Me).ToString("0.0")} q {_q.Count} hint {_lastHint}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "free":
                _cellDoor.Open = true;
                Follow();
                Player.Teleport(W(new Vector3(0, 1.4f, 3.0f)), Mathf.DegToRad(RootYawDeg));
                break;
            case "kill": Damage(1000, null, true); break;
            case "flicker":
                _cellDoor.Open = true;
                Player.Teleport(W(L(Me) + new Vector3(0, 1.4f, 0.6f)), Mathf.DegToRad(RootYawDeg));
                _flickT = 1;
                break;
            case "loop": _cellDoor.Open = true; Follow(); Player.Teleport(W(new Vector3(0, 1.4f, 2.0f)), Mathf.DegToRad(RootYawDeg)); _testLoop = 35; break;
            case "radio":
                for (int i = 0; i < 8; i++)
                {
                    _q.Clear(); _bcastGap = 0; Compose();
                    var missing = _q.Where(c => !System.IO.File.Exists(AnnexMesh.AssetPath($"tower084_{c}.wav"))).ToList();
                    GD.Print($"[084] msg: {string.Join(",", _q)} | {Radio.TowerText.Trim()} | missing {missing.Count}");
                }
                _q.Clear();
                break;
        }
        GD.Print($"[084] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-084

Object Class: Euclid

Special Containment Procedures: SCP-084 is under a full non-interaction order. A continuous surveillance watch is to be maintained around the active area. Civilians approaching the active area are to be detained for evaluation. No personnel are to enter the active area without the express vocal and written permission of no fewer than two (2) members of O5 Command.

Sentries are to maintain line-of-sight with one another and to perform compass and landmark checks. A failed vocal roll-call is to result in full recall orders and re-evaluation by Special Response teams. Any fluctuation of the active area is to result in full recall.

No radio, GPS, television, telephone or camera devices are permitted within 100 m of the active area. Transmissions from SCP-084 are catalogued by autonomous systems; the Site-19 Signal Analysis room holds the logging equipment and SCP-084-1.

Description: SCP-084 is a large radio tower standing in an open field with two small outbuildings, at the centre of an area of approximately 200 m in diameter. Within this area space is unbounded: SCP-084 cannot be reached, and appears to jump between positions.

A town is assumed to have stood in or around the original area. It has a fixed population of 343. Its residents do not age and do not stay dead: subjects ""flicker"" and are found alive seconds after death, with mortal wounds frozen and closing. Overlaps caused by spatial distortion have a markedly detrimental effect on living tissue.

SCP-084-1: a resident recovered from the town. Polite and cooperative. Speech from SCP-084-1 may arrive several seconds after it has stopped speaking. Staff are not to discuss the date with SCP-084-1.";

    const string LogText = @"Log 084-A4 (excerpt)

Observed effects on subjects within the active area:

- Limbs or heads ""blur"" and spin for several seconds. Subjects report no pain.
- ""Looping"": an action is repeated over 8 to 20 seconds, sometimes with teleportation. Rarely, a subject is looped permanently.
- Food, water and sleep become unnecessary. One subject believes they have not eaten for five (5) years.
- Subjects may pass through solid matter for random periods. A subject inside matter when the effect ends is fused with it.
- Sound beyond five metres is muffled and echoing. Speech may be heard several seconds after the subject has stopped speaking.
- The sky and the day/night cycle change at random.

Transmissions: [DATA EXPUNGED]. Cataloguing remanded to autonomous systems.";
}
