using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-114 "Bringer of Conflict" (Unknown Author, rewritten by bleggs). User-approved card 2026-12-22. HCZ Level 3: the top room
/// with its dumbwaiter and note slot, the emergency stairs, forty metres down a plain cell. She is a woman of about forty, wary,
/// who doesn't know what she does to people, and answers only in writing. She is nobody's enemy here and can't be attacked. Once
/// the facility is breached she walks the halls alone, keeping away from people. Within a dozen metres of her everyone argues,
/// then fights: groups, monsters, and the player, whose sight reddens and whose aim drifts to friends. Kind notes and food earn
/// her trust, and she follows at a distance for a while. In co-op, too long beside her lets players' bullets hurt each other.
/// </summary>
public sealed class Scp114 : AnnexModule
{
    public override string Number => "114";
    public override string Title => "Bringer of Conflict";
    public override string ObjectClass => "Euclid";
    public override string Zone => "HCZ";
    public override float Width => 9f;
    public override float Depth => 9f;
    public override int EntranceKey => 3;
    public override Aabb? Realm => new Aabb(new Vector3(-5f, -41f, -0.5f), new Vector3(10f, 13f, 14f));

    const float H = 3f, Y = -40, Range = 12;
    static readonly Vector3 StairAt = new(2.7f, 0, 8.72f), LowDoor = new(2.7f, Y, 1.7f), SlotAt = new(-1.6f, 1.1f, 8.8f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    NpcHuman _she = null!; Node3D _scarf = null!; Vector3 _goal; float _think, _follow, _trust, _ate, _fightT, _noteT; bool _out; int _slotStep;
    PlayerController? _friend;
    readonly Dictionary<NpcHuman, float> _heat = new();
    float _ire, _mutter = 8, _stairT = -1; bool _down; string _reply = "";       // each player's own
    /// <summary>SCP-122's light takes the edge off (added to by its module, used up here).</summary>
    public static float Soothe;
    static Scp114? _me;
    Vector3 _wasAt; int _stood, _moves;   // where she last got to, how many looks round she has stood there; times let out again

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.1f, Y, 7.0f), new Vector3(-0.95f, Y + 1.05f, 9.6f));
    public override float? PhotoFov => 52;

    public override void Build()
    {
        _me = this;
        float hw = Width / 2;
        var conc = AnnexKit.Mat("concretewall.jpg"); var floor = AnnexKit.Mat("concretefloor.jpg");
        Shell(floor, conc, AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(-1.8f, H - 0.15f, 3), new Color(1f, 0.95f, 0.88f), 1.25f, 9); Kit.Light(new Vector3(1.8f, H - 0.15f, 6.8f), new Color(1f, 0.95f, 0.88f), 1.25f, 9);
        // the back wall: the dumbwaiter, the note slot under it, the stair door
        Model("dumbwaiter114", new Vector3(-1.6f, 1.35f, Depth - 0.004f), 0);
        Kit.Collider(new Vector3(-1.6f, 0.45f, Depth - 0.2f), new Vector3(1.0f, 0.9f, 0.4f));
        ClickBox(SlotAt + new Vector3(0, 0.3f, -0.05f), new Vector3(0.45f, 0.5f, 0.25f), 2f, Slot).Takes(i => { if (!IsFood(i.Data.TempName)) return false; Inv.SelectedItem = i; Slot(); return true; });
        WallMount(Kit.Plate("MEALS 07:00  12:00  18:00\nNOTES IN THE TRAY. BE POLITE.", new Vector3(-1.6f, 2.32f, Depth - 0.004f), 180, 1.0f, AnnexPlates.Style.White), "114 meals");
        Model("stairdoor114", new Vector3(StairAt.X, 0, Depth - 0.004f), 0);
        ClickBox(new Vector3(StairAt.X, 1.05f, Depth - 0.08f), new Vector3(0.5f, 1.05f, 0.12f), 2f, () => Stairs(true), () => _stairT < 0);
        WallMount(Kit.Plate("STAIRS - EMERGENCY USE ONLY\n40 M", new Vector3(StairAt.X, 2.42f, Depth - 0.004f), 180, 0.9f, AnnexPlates.Style.Caution), "114 stairs");
        WallMount(Kit.Plate("MAXIMUM STAY IN THIS ROOM\n15 MINUTES, ALONE", new Vector3(-hw + 0.004f, 1.9f, 4.4f), 90, 0.9f, AnnexPlates.Style.Danger), "114 stay");
        Model("desk", new Vector3(-2.7f, 0, 1.0f), 180, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-2.7f, 0, 1.85f), 0, 1f, true);
        Doc("Document SCP-114", DocText, new Vector3(-3.0f, 0.79f, 1.1f)); Doc("SCP-114 Correspondence", Letters, new Vector3(-2.4f, 0.79f, 1.12f));
        Model("cabinet041", new Vector3(hw - 0.3f, 0, 2.6f), 90, true);
        Model("foodtrolley114", new Vector3(-3.6f, 0, 6.9f), -80, true);
        Item("Bread and Dates", "meal114", new Vector3(-3.6f, 0.9f, 6.75f)); Item("Bread and Dates", "meal114", new Vector3(-3.58f, 0.9f, 7.1f));

        // forty metres down: the landing at the foot of the stairs, a door, the cell
        const float LH = 2.8f, SH = 11f, Wall0 = 4.0f, End = 12.6f; float lw = 4.5f;
        var cell = AnnexKit.Mat("whitewall.jpg");
        WallMat = conc;
        // the shaft bottom is tall; its stairs wind up into the dark
        // (the wall between it and the cell is one wall with the doorway in it: user 2026-12-23, each room had a solid wall of its own there)
        Kit.Room(1.2f, 0.6f, lw, Wall0 - 0.13f, Y, SH, floor, conc, AnnexModels12.Dark, null, true, skipSides: 4);
        Kit.Wall(new Vector3(lw, Y, Wall0 - WallT / 2), new Vector3(1.2f, Y, Wall0 - WallT / 2), SH, conc, new[] { new AnnexKit.Hole(lw - LowDoor.X - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH) }, WallT, reveals: false);
        Model("shaftstairs114", new Vector3((1.2f + lw) / 2, Y, (0.6f + Wall0 - 0.13f) / 2), 0);
        Kit.Collider(new Vector3((1.2f + lw) / 2, Y + 0.6f, 0.6f + 0.46f), new Vector3(3.2f, 1.2f, 0.92f));       // the first flight: up it goes through the click
        ClickBox(new Vector3(LowDoor.X, Y + 1.1f, 1.0f), new Vector3(1.3f, 1.0f, 0.4f), 2.2f, () => Stairs(false), () => _stairT < 0);
        Kit.Light(new Vector3(2.7f, Y + 2.5f, 3.0f), new Color(1f, 0.9f, 0.75f), 0.6f, 5);
        Kit.Room(-lw, Wall0 + 0.13f, lw, End, Y, LH, floor, cell, AnnexKit.Mat("ceiling.jpg"), null, true, skipSides: 1);
        Kit.Wall(new Vector3(-lw, Y, Wall0 + WallT / 2), new Vector3(lw, Y, Wall0 + WallT / 2), LH, cell, new[] { new AnnexKit.Hole(lw + LowDoor.X - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH) }, WallT, revealMat: conc);
        Door(new Vector3(2.7f, Y, Wall0), 0);
        Kit.Light(new Vector3(0, Y + LH - 0.15f, 8.2f), new Color(1f, 0.92f, 0.8f), 1.5f, 11);
        Model("bed", new Vector3(-3.7f, Y, 11.2f), 0, true);
        Model("prayerrug114", new Vector3(0.4f, Y, 10.4f), 28); Model("bookshelf114", new Vector3(-4.3f, Y, 7.0f), -90, true);
        Model("lowtable114", new Vector3(-1.9f, Y, 8.6f), 0, true); Model("cushion114", new Vector3(-1.9f, Y, 7.75f), 0);
        Doc("SCP-114's Journal (one page)", Journal, new Vector3(-1.9f, Y + 0.36f, 8.55f));
        Model("dumbwaiter114", new Vector3(3.2f, Y + 1.35f, End - 0.004f), 0); Kit.Collider(new Vector3(3.2f, Y + 0.45f, End - 0.2f), new Vector3(1.0f, 0.9f, 0.4f));
        Model("sink103", new Vector3(lw - 0.3f, Y, 8.6f), 90, true);
        Model("curtain103", new Vector3(3.9f, Y, 6.2f), 90);

        // she: no name anyone wrote down
        _she = Human(NpcHuman.Kind.Clerk, new Vector3(-1.2f, Y, 9.6f), 180, "SCP-114");
        _she.Reskin("w114.jpg"); _she.State = 99; _she.NoGroup = true; _she.AnimByMotion = true; _she.ScpTag = "114"; _she.ScpProof = true; _she.Undying = true; _she.NoGun = true; _she.ModelScale = 0.94f;
        _she.DamageHook = (_, _, _) => true;
        _scarf = new Node3D { Name = "Scarf114" }; A.AddChild(_scarf); if (AnnexModels.Make("scarf114") is { } sc) _scarf.AddChild(sc);
        _she.PoseHook = Dress;
        _scarf.GlobalPosition = _she.GlobalPosition + Vector3.Up * 0.75f; Dress(_she);   // on her from the start: her body isn't posed until somebody comes near, and it lay in the corridor till then (user 2026-12-23)
        AnnexRoomSync.Spawned.Add(_scarf);
        A.AddClickable(this, _she, 2.6f, Meet, null).Takes(i => { if (!IsFood(i.Data.TempName)) return false; Inv.SelectedItem = i; Meet(); return true; }).Roams = true;
        var t = NpcHuman.AddThreat(_she, false, null, () => _out); t.Label = "114"; t.Nav = true;
        if (A.InGrid && !Annex.PhotoMode) _think = 70 * 3;       // she leaves in the breach: see Tick
        AnnexEffects.Debuffs.Add(() => _ire > 15 ? ("paranoid", "Furious", _ire > 60, Mathf.Clamp(_ire / 100, 0, 1)) : null);
        AnnexEffects.CuredAll += () => _ire = 0;
        ScpAttack.Attempted += n => { if (n == "114") { _ire = Mathf.Max(0, _ire - 15); Say("Your finger won't close. You're holding the thing the wrong way round, and you can't think why you raised it.", 4); } };
    }

    /// <summary>For the tests: how far the scarf is from her neck.</summary>
    string Worn => $"she {L(_she.GlobalPosition):0.0} visible {_she.IsVisibleInTree()} scarf {_scarf.GlobalPosition.DistanceTo(_she.GlobalPosition):0.00} m from her, shown {_scarf.IsVisibleInTree()}";
    void Dress(NpcHuman n)
    {
        if (!GodotObject.IsInstanceValid(_scarf) || n.NeckGlobal is not { } g) return;
        _scarf.GlobalTransform = new Transform3D(g.Basis.Orthonormalized(), g.Origin);
        _scarf.GlobalRotation = new Vector3(0, Mathf.DegToRad(n.Yaw), 0);
    }

    Vector3 Feet => _she.GlobalPosition + Vector3.Down * 0.64f;

    // ---------------------------------------------------------------- the stairs

    void Stairs(bool down)
    {
        _stairT = 0; _down = down;
        Sfx.Play3D(Player, "SFX\\Door\\DoorOpen1.ogg", 6, 0.6f);
    }
    void StairTick(float dt)
    {
        if (_stairT < 0) return;
        float was = _stairT; _stairT += dt;
        if (Player.KillTimer < 0) { _stairT = -1; Player.Playable = true; A.Ui.Fade = 0; return; }
        Player.Playable = false;
        A.Ui.Fade = _stairT < 0.7f ? _stairT / 0.7f : Mathf.Clamp((4.4f - _stairT) / 0.8f, 0, 1);
        if (_stairT is > 0.8f and < 3.4f && (int)(was / 0.42f) != (int)(_stairT / 0.42f) && !Player.CantHear) Sfx.Play2D(Root, $"SFX\\Step\\StepMetal{Rand(1, 8)}.ogg", 0.5f);
        if (was < 1 && _stairT >= 1) { Say(_down ? "Two hundred and thirty steps down." : "Two hundred and thirty steps up.", 4); Player.Stamina = Mathf.Max(0, Player.Stamina - (_down ? 15 : 55)); }
        if (was < 2.4f && _stairT >= 2.4f) Player.Teleport(W(_down ? new Vector3(2.7f, Y + 0.72f, 2.7f) : new Vector3(2.7f, 0.72f, 7.7f)), Mathf.DegToRad(RootYawDeg + (_down ? 180 : 0)));
        if (_stairT >= 4.4f) { _stairT = -1; Player.Playable = true; A.Ui.Fade = 0; }
    }

    // ---------------------------------------------------------------- notes

    static bool IsFood(string t) => t is "meal114" or "sandwich119" or "ration081" or "fruit124" or "apple026" or "cereal093" or "cupcake066" or "candy124" or "lettuce111";

    /// <summary>Test: down the stairs, through the door on foot-high rays, into the cell.</summary>
    string WayThrough()
    {
        var sp = Root.GetWorld3D().DirectSpaceState; var r = new System.Text.StringBuilder();
        foreach (float x in new[] { -0.45f, 0f, 0.45f }) foreach (float y in new[] { 0.3f, 1.2f, 2.0f })
        { var h = sp.Cast(Ray.Q(W(LowDoor with { X = LowDoor.X + x, Y = Y + y, Z = 3.2f }), W(LowDoor with { X = LowDoor.X + x, Y = Y + y, Z = 5.0f }), 1)); r.Append(h.Count == 0 ? "open " : $"BLOCKED({x:0.0},{y:0.0}) "); }
        return r.ToString();
    }

    void Slot()
    {
        if (Inv.SelectedItem is { } it && IsFood(it.Data.TempName))
        {
            Inv.RemoveItem(it); Sound(AnnexMesh.AssetPath("clunk087.wav"), SlotAt, 6, 0.5f);
            if (_out) { Say("The dumbwaiter goes down and comes back with the food still on it. Nobody's there.", 5); return; }
            _ate++; Trust(12); _reply = "Thank you. It is warm."; _noteT = 5; Say("The dumbwaiter goes down.", 3); return;
        }
        Write(true);
    }

    void Write(bool slot)
    {
        A.Ui.ShowDialog(slot ? "Note tray" : "You take out a pen", slot ? "There are blank cards and a pen. What do you write?" : "She stops, keeps her distance, and waits to see what you're writing.",
            new[] { "\"I mean you no harm.\"", "\"Are you hungry?\"", "\"You can walk with me for a while.\"", "(Write nothing.)" }, i =>
            {
                if (i is < 0 or > 2) return;
                if (slot && _out) { Say("The tray goes down and comes back with your own card on it.", 4); return; }
                bool first = i != _slotStep - 1; _slotStep = i + 1;
                if (first) Trust(i == 0 ? 10 : i == 1 ? 8 : 0);
                string answer = i switch
                {
                    0 => _trust > 30 ? "\"I know. The others say it too, and then they shout.\"" : "\"People always say this first.\"",
                    1 => _trust > 30 ? "\"A little. Is there bread?\"" : "\"They send food three times a day. It is enough.\"",
                    _ => _trust >= 25 ? "\"For a while. Not close.\"" : "\"No. I am sorry.\"",
                };
                if (i == 2 && !slot && _trust >= 25) { _follow = 180; _friend = Player; if (Log) GD.Print("[114] follows"); }
                if (slot) { _reply = answer; _noteT = 5; Say("The tray goes down.", 3); }
                else Say($"She writes on the back of your card and holds it up. {answer}", 7);
            });
    }

    void Meet()
    {
        if (Inv.SelectedItem is { } it && IsFood(it.Data.TempName))
        {
            Inv.RemoveItem(it); Trust(25); _ate++;
            Say("You put the food down and step back. After a moment she takes it, and touches her hand to her chest.", 6);
            return;
        }
        Write(false);
    }

    void Trust(float n) { _trust = Mathf.Clamp(_trust + n, 0, 100); if (Log) GD.Print($"[114] trust {_trust:0}"); }

    // ---------------------------------------------------------------- walking

    public override bool CanBreach => true;
    public override bool ForceBreach() { if (_out) return false; LetOut(); return true; }

    void LetOut()
    {
        _out = true; _think = 0;
        Vector3? at = null;
        if (Facility.Waypoints.Count > 0)
        {
            // somewhere quiet in her zone, a good way from any player
            var me = Root.GlobalPosition;
            for (int i = 0; i < 60 && at == null; i++)
            {
                var b = Facility.Waypoints[Rng.Next(Facility.Waypoints.Count)]; var p = new Vector3(b.X * K, b.Y * K, -b.Z * K);
                if (p.DistanceTo(me) < 60 && Mathf.Abs(p.Y - me.Y) < 2 && Players.NearestDistance(p) > 18 && Facility.RoomAt(p + Vector3.Up * 0.5f) is { } r && !Population.IsScpRoom(r)) at = p with { Y = AnnexWorld.Floor(A, p + Vector3.Up * 0.4f) };
            }
        }
        _she.WarpTo(at ?? W(new Vector3(0, 0, 4)));
        _goal = _she.GlobalPosition;
        if (Log) GD.Print($"[114] out at {_she.GlobalPosition:0}");
    }

    void Think()
    {
        var me = Feet;
        if (!_out)
        {
            // in the cell she keeps to the side away from whoever came in
            var near = Players.Nearest(_she.GlobalPosition);
            if (near == null || near.GlobalPosition.DistanceTo(_she.GlobalPosition) > 7) return;
            var spots = new[] { new Vector3(-1.2f, Y, 9.6f), new Vector3(-3.2f, Y, 8.6f), new Vector3(1.8f, Y, 11.2f), new Vector3(-2.4f, Y, 5.6f), new Vector3(2.2f, Y, 7.4f) };
            _goal = W(spots.OrderByDescending(s => W(s).DistanceTo(near.GlobalPosition) - 0.35f * W(s).DistanceTo(me)).First());
            return;
        }
        if (_follow > 0 && _friend is { } f && GodotObject.IsInstanceValid(f) && f.KillTimer >= 0) return;
        // away from people: the waypoint nearby that's farthest from everyone
        var crowd = AnnexWorld.Living(A).Where(p => p.Npc != _she).Select(p => p.At).ToList();
        foreach (var p in Players.All) crowd.Add(p.GlobalPosition);
        float Alone(Vector3 at) => crowd.Count == 0 ? 20 : Mathf.Min(20, crowd.Min(c => c.DistanceTo(at)));
        // getting nowhere (somebody or something in the way): somewhere else
        if (me.DistanceTo(_wasAt) > 2.5f) { _wasAt = me; _stood = 0; } else _stood++;
        bool stuck = _stood >= 5;
        if (me.DistanceTo(_goal) > 1.5f && Alone(_goal) > 9 && !stuck) return;
        // only where she can get to: the quietest spots were often behind doors she has no card for, and she stood at the
        // nearest wall to them for good (user 2026-12-25, a corner of an HCZ hall)
        var reach = Population.ReachableRooms(_she);
        if (reach.Count < 6 && A.InGrid && _moves < 8 && Players.NearestDistance(me) > 18)
        {
            _moves++; if (Log) GD.Print($"[114] shut in at {me:0} ({reach.Count} rooms): elsewhere");
            LetOut(); _wasAt = _she.GlobalPosition; _stood = 0; return;
        }
        if (stuck) _stood = 0;
        var spots1 = reach.Where(r => !Population.IsScpRoom(r.Key)).Select(r => r.Value.at).Where(p => p.DistanceTo(me) is >= 5 and <= 45 && Mathf.Abs(p.Y - me.Y) <= 2 && (!stuck || p.DistanceTo(_goal) > 3)).ToList();
        Vector3 best = _goal; float bs = -99;
        for (int i = 0; i < 24 && spots1.Count > 0; i++)
        {
            var p = spots1[Rng.Next(spots1.Count)];
            float s = Alone(p) - p.DistanceTo(me) * 0.12f + Rnd(0, 4); if (s > bs) { bs = s; best = p; }
        }
        _goal = best;
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode && GodotObject.IsInstanceValid(_she)) { _she.WarpTo(W(new Vector3(-0.95f, Y, 9.6f))); _she.Yaw = RootYawDeg - 16; }
        if (GodotObject.IsInstanceValid(_she) && GodotObject.IsInstanceValid(_scarf)) { Dress(_she); _scarf.Visible = _she.IsVisibleInTree(); }   // out of view she isn't posed, and it hung in the air where she was last seen (user 2026-12-27)
        if (Annex.PhotoMode || !GodotObject.IsInstanceValid(_she)) return;
        float dt = ft / 70f;
        if (A.InGrid && !_out) LetOut();
        _she.State = 99;
        if ((_think -= ft) <= 0) { _think = 70 * 1.5f; Think(); }
        Vector3? goal = _goal; float speed = 0.012f;
        if (_out && _follow > 0)
        {
            _follow -= dt;
            if (_friend is not { } f || !GodotObject.IsInstanceValid(f) || f.KillTimer < 0) _follow = 0;
            else
            {
                float d = f.GlobalPosition.DistanceTo(_she.GlobalPosition);
                goal = d > 7 ? f.GlobalPosition : null; speed = d > 12 ? 0.02f : 0.013f;
                if (_follow <= 0) { using var __f = Players.FocusOn(f); Say("She has stopped. She lifts one hand, turns, and goes her own way.", 6); _trust = Mathf.Max(0, _trust - 15); _friend = null; }
            }
        }
        if (goal is { } g && new Vector2(g.X - _she.GlobalPosition.X, g.Z - _she.GlobalPosition.Z).Length() > 0.9f && _she.PuppetWalk(g)) _she.ExtraMove = speed;
        if (_noteT > 0 && (_noteT -= dt) <= 0) { Sound(AnnexMesh.AssetPath("clunk087.wav"), SlotAt, 6, 0.5f); SayNear(W(SlotAt), $"The dumbwaiter comes back up. On a card, in careful English: {(_reply.StartsWith('"') ? _reply : $"\"{_reply}\"")}", 8); }
        Conflict(dt);
        Monsters(dt);
    }

    /// <summary>What she does to everyone near her: a minute of quarrel, then blows. Never at her.</summary>
    void Conflict(float dt)
    {
        var at = _she.GlobalPosition;
        foreach (var h in NpcHuman.All)
        {
            if (h == _she || !GodotObject.IsInstanceValid(h) || h.IsDead || h.KnockedOut > 0 || !h.Visible || ScpAttack.NumberOf(h) != null) continue;
            bool near = h.At.DistanceTo(at) < Range;
            _heat.TryGetValue(h, out float t);
            if (!near && t <= 0) continue;
            float n = near ? t + dt : t - dt * 0.6f;
            if (n <= 0) { _heat.Remove(h); continue; }
            _heat[h] = n;
            if (!near) continue;
            if (t < 12 && n >= 12) Quarrel(h);
            if (n > 34 && (int)(n / 7) != (int)(t / 7))
            {
                var foe = Foe(h);
                var pl = Players.Nearest(h.GlobalPosition);
                if (foe != null) { h.Attack(foe); if (Log) GD.Print($"[114] {h.Name} attacks {foe.Name}"); }
                else if (pl != null && pl.GlobalPosition.DistanceTo(h.GlobalPosition) < 9) { using var __f = Players.FocusOn(pl); h.AttackPlayer(); if (Log) GD.Print($"[114] {h.Name} attacks player {pl.Slot}"); }
            }
        }
        if (_heat.Count > 40) foreach (var k in _heat.Keys.Where(k => !GodotObject.IsInstanceValid(k)).ToList()) _heat.Remove(k);
    }

    NpcHuman? Foe(NpcHuman h) => NpcHuman.All.Where(o => o != h && o != _she && GodotObject.IsInstanceValid(o) && !o.IsDead && o.KnockedOut <= 0 && o.Visible && ScpAttack.NumberOf(o) == null && o.GlobalPosition.DistanceTo(h.GlobalPosition) < 9).OrderBy(o => o.GlobalPosition.DistanceTo(h.GlobalPosition)).FirstOrDefault();   // (its own method: written in the loop above it made .NET garbage for every person, every tick)
    static readonly string[] Lines = { "\"You've been breathing on me since the checkpoint.\"", "\"Who asked you?\"", "\"You looked at my card. I saw you look at it.\"", "\"Say that again. Go on, say it again.\"", "\"You always walk like that. On PURPOSE.\"" };
    void Quarrel(NpcHuman h) { if (NpcHuman.All.Any(o => o != h && o != _she && GodotObject.IsInstanceValid(o) && !o.IsDead && o.GlobalPosition.DistanceTo(h.GlobalPosition) < 9)) SayNear(h, $"{h.DisplayName}: {Lines[Rand(0, Lines.Length - 1)]}", 4); }

    /// <summary>Two creatures near her go for each other and forget everyone else.</summary>
    void Monsters(float dt)
    {
        if (!_out || (_fightT -= dt) > 0) return;
        _fightT = 2;
        var near = AnnexVoid.Monsters(A).Where(m => m.Visible && m.ProcessMode != Node.ProcessModeEnum.Disabled && m is not Npc173 && m.GlobalPosition.DistanceTo(_she.GlobalPosition) < Range).ToList();
        if (near.Count < 2) return;
        _fightT = 14;
        foreach (var m in near) AnnexVoid.Stun(m, 8);
        SayNear(near[0], "They have forgotten you. They are tearing at each other.", 5, 14);
        NpcHuman.Noise(near[0].GlobalPosition, 25);
        Sfx.Play3D(near[0], AnnexMesh.AssetPath("growl065_1.wav"), 16, 1f);
        if (Log) GD.Print($"[114] {near.Count} creatures fight");
    }

    /// <summary>Whether this player's bullets now find their friends (PlayerGun asks).</summary>
    public static bool Enraged(PlayerController p) => _me is { } m && GodotObject.IsInstanceValid(m.Root) && p.Slot is >= 0 and < 32 && (m._rage & (1 << p.Slot)) != 0;
    int _rage;

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f;
        StairTick(dt);
        if (Annex.PhotoMode || Player.KillTimer < 0) { _rage &= ~(1 << Player.Slot); return; }
        if (!GodotObject.IsInstanceValid(_she)) return;   // (a joined player's machine: the host's is there instead)
        bool near = Player.GlobalPosition.DistanceTo(_she.GlobalPosition) < Range;
        _ire = Mathf.Clamp(_ire + (near ? dt * 1.15f : -dt * 2.5f) - Soothe, 0, 100); Soothe = 0;
        if (_ire > 60) _rage |= 1 << Player.Slot; else _rage &= ~(1 << Player.Slot);
        if (_ire <= 8) return;
        A.Ui.Tint(new Color(0.55f, 0.02f, 0f, 0.26f * _ire / 100)); A.Ui.Vignette(new Color(0.5f, 0, 0), _ire / 100 * 0.7f);
        if ((_mutter -= dt) <= 0)
        {
            _mutter = Rnd(11, 18);
            var line = _ire > 60 ? new[] { "They're laughing at you. They must be.", "One good swing. That's all it would take.", "Everyone in here has had it coming for a long time." } : new[] { "The lights are too loud.", "Somebody left that door open just to annoy you.", "Your jaw hurts. You've been clenching it." };
            Say(line[Rand(0, line.Length - 1)], 4);
        }
        if (_ire < 45) return;
        Node3D? who = null; float best = 10;
        foreach (var h in NpcHuman.All) if (h != _she && GodotObject.IsInstanceValid(h) && !h.IsDead && h.Visible && h.GlobalPosition.DistanceTo(Player.GlobalPosition) is var d && d < best) { best = d; who = h; }
        foreach (var p in Players.All) if (p != Player && p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(Player.GlobalPosition) is var d2 && d2 < best) { best = d2; who = p; }
        if (who == null) return;
        var to = who.GlobalPosition - Player.GlobalPosition;
        Player.YawDeg += (Mathf.Wrap(Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z)) - Player.YawDeg + 180, 0, 360) - 180) * 0.0045f * (_ire - 45) / 55 * ft;
    }

    public override IEnumerable<Vector3>? CoastBodies => _out ? new[] { _she.GlobalPosition } : null;
    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "meal114") return false;
        Inv.RemoveItem(item); Player.Stamina = Mathf.Min(100, Player.Stamina + 40); Say("Flat bread and dates. You were hungrier than you knew.", 4); return true;
    }

    public override string[] Afflictions => new[] { "_ire" };
    public override string[] PerPlayer => new[] { "_ire", "_mutter", "_stairT", "_down" };
    public override void SaveLive(Dictionary<string, string> into) { var p = _she.GlobalPosition; into["Annex114.s"] = FormattableString.Invariant($"{(_out ? 1 : 0)};{_trust};{_follow};{p.X};{p.Y};{p.Z};{_friend?.Slot ?? -1}"); }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex114.s", out var s)) return;
        var f = s.Split(';').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); if (f.Length < 7) return;
        _out = f[0] == 1; _trust = f[1]; _follow = f[2]; _she.WarpTo(new Vector3(f[3], f[4] - 0.64f, f[5])); _goal = _she.GlobalPosition;
        _friend = Players.All.FirstOrDefault(p => p.Slot == (int)f[6]);
    }
    public override string Describe() => !GodotObject.IsInstanceValid(_she) ? "she is gone" : $"{Worn} out {_out} trust {_trust:0} follow {_follow:0} at {L(_she.GlobalPosition):0.0} ire {_ire:0} heat {_heat.Count} rage {_rage}";

    int _tst; readonly List<NpcHuman> _tn = new();
    public override int StepTest => 62;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 114 {arg}: {s}");
        _tst++;
        switch (arg)
        {
            case "stairs": if (_tst == 1) { Player.Teleport(W(new Vector3(2.7f, 0.7f, 7.6f)), 0); Stairs(true); } if (_tst == 18) { P($"at {PlayerLocal:0.0} playable {Player.Playable}"); Stairs(false); } if (_tst == 36) P($"at {PlayerLocal:0.0} playable {Player.Playable}"); break;
            case "cell": if (_tst == 1) Player.Teleport(W(new Vector3(1.6f, Y + 0.7f, 5.2f)), Mathf.DegToRad(RootYawDeg + 200)); if (_tst is 2 or 30) P(Describe()); break;
            case "way": if (_tst == 2) P("lower doorway: " + WayThrough()); break;
            case "fight":
                if (_tst == 1) { LetOut(); _she.WarpTo(W(new Vector3(0, 0, 7))); _goal = _she.GlobalPosition; _think = 99999; foreach (var (k, x) in new[] { (NpcHuman.Kind.ClassD, -2f), (NpcHuman.Kind.ClassD, 0f), (NpcHuman.Kind.Clerk, 2f) }) { var h = Human(k, new Vector3(x, 0, 4), 0, "Test " + _tn.Count); h.MakeAutonomous(k == NpcHuman.Kind.Clerk ? HumanRole.Scientist : HumanRole.ClassD, h.GlobalPosition, 0); _tn.Add(h); _heat[h] = 30; } Player.Teleport(W(new Vector3(-3.5f, 0.7f, 2.4f)), 0); }
                if (_tst is 20 or 60) P($"{string.Join(", ", _tn.Select(h => $"{h.Name} {h.GoalName} hp{h.Health:0}{(h.IsDead ? " dead" : "")}{(h.KnockedOut > 0 ? " ko" : "")}"))} she hp {_she.Health:0} {(_she.IsDead ? "DEAD" : "ok")}"); break;
            case "ire": if (_tst == 1) { LetOut(); _she.WarpTo(W(new Vector3(0, 0, 7))); _goal = _she.GlobalPosition; _think = 99999; Player.Teleport(W(new Vector3(0, 0.7f, 3)), 0); _tn.Add(Human(NpcHuman.Kind.ClassD, new Vector3(3, 0, 3), 0, "D-1140")); _tn[0].State = 99; _ire = 70; Player.YawDeg = RootYawDeg + 180; } if (_tst is 2 or 30) P($"ire {_ire:0} yaw {Player.YawDeg - RootYawDeg:0} enraged {Enraged(Player)}"); break;
            case "trust":
                if (_tst == 1) { LetOut(); _she.WarpTo(W(new Vector3(0, 0, 7))); _goal = _she.GlobalPosition; _think = 99999; Player.Teleport(W(new Vector3(0, 0.7f, 5)), 0); var b = ToBlitz(Player.GlobalPosition); var i = Facility.SpawnItem("Bread and Dates", "meal114", b.X, b.Y, b.Z); Inv.PickItem(i); Inv.SelectedItem = i; Meet(); P($"{Describe()} | {Messages.Text}"); _follow = 60; _friend = Player; Player.Teleport(A.ToGlobal(new Vector3(18, 0.7f, 0)), 0); if (Entrance != null) Entrance.Open = true; }
                if (_tst is 5 or 60) P($"she is {_she.GlobalPosition.DistanceTo(Player.GlobalPosition):0.0} m away, follow {_follow:0}"); break;
            case "shot": if (_tst == 1) { LetOut(); _she.WarpTo(W(new Vector3(0, 0, 5))); _goal = _she.GlobalPosition; } if (_tst == 3) { _she.TakeBullet(90, true); _she.TakeHit(null, false, Player.GlobalPosition); P($"hp {_she.Health:0} dead {_she.IsDead} ko {_she.KnockedOut:0}"); } break;
            case "scarf": if (_tst == 1) { LetOut(); _she.WarpTo(W(new Vector3(0, 0, 2))); _think = 99999; Player.Teleport(W(new Vector3(0, 0.7f, 5)), Mathf.DegToRad(RootYawDeg)); } if (_tst == 3) { _she.WarpTo(W(new Vector3(0, 0, -1.5f))); Player.Teleport(W(new Vector3(0, 0.7f, 8)), Mathf.DegToRad(RootYawDeg + 180)); } _goal = _she.GlobalPosition; if (_tst is 2 or 6) P($"{Worn} in view {_she.CamSeen}"); break;
            case "look": if (_tst == 1) { LetOut(); _she.WarpTo(W(new Vector3(0, 0, 5))); _goal = _she.GlobalPosition; _think = 99999; Player.Teleport(W(new Vector3(0, 0.7f, 2.6f)), Mathf.DegToRad(RootYawDeg + 180)); _she.Yaw = RootYawDeg; } _ire = 0; break;
        }
    }

    const string DocText = @"Item #: SCP-114

Object Class: Euclid

Special Containment Procedures: SCP-114 is kept in a standard humanoid cell at the bottom of a 40 m shaft, so that no member of staff comes near her by accident. The staircase is for emergencies only. Meals go down by dumbwaiter three times a day. She may send written requests by the same way. So far she has been granted one Qur'an (Arabic), one prayer rug, and one blank journal with pens.

Description: SCP-114 is a Pashtun woman from Afghanistan, about 40 years old, 160 cm tall. People within ten to fifteen metres of her become aggressive over trivial things and suspect one another of hostile motives. Arguments begin after one to three minutes, and always become violent.

Nobody affected has ever been hostile to SCP-114 herself. Persons ordered to harm her find that they cannot.

SCP-114 does not know that she causes this. She has been around violence for as long as this has been going on, and seems to believe that it is simply how people are. She is very wary of people. She does not speak to staff, but she will answer a note, if it is a polite one.";

    const string Letters = @"CORRESPONDENCE VIA DUMBWAITER (translated)

STAFF: Do you need anything?
SCP-114: A book. Any book. Thank you.

STAFF: Is the food all right?
SCP-114: It is hot. Thank the cook.

STAFF: Do you know why you are here?
SCP-114: I thought that it was so that I would be safe.

STAFF: From what?
SCP-114: From the shouting.

Note by Dr. Farrow: I came off a fifteen-minute shift in the top room and accused my own brother of stealing a stapler. She has lived with this for ten years. She thinks it is US. Be polite in the notes. It costs nothing, and she keeps them.";

    const string Journal = @"(A page in Pashto, with a translation clipped to it.)

The door at the bottom of the stairs is open today, and nobody shouted.

I have counted the steps. I shall go up slowly and look at the rooms when they are empty. If I hear people I will go another way. When people are together they always begin to fight, and I do not want to be the one who sees it again.

Somebody wrote to me last week: 'I hope you are well.' I have put it in the book, so that it stays flat.";
}
