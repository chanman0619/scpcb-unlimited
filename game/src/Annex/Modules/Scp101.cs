using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-101 "Hungry Bag" (Jo Black). User-approved card 2026-12-22: it takes the shape of one of the storage items (clipboard,
/// wallet, medical bag, bandolier) and turns up once among the facility's loot; it works as one with a 5x5 store, taking what
/// that kind takes; every item put in has a 25% chance of a bite that takes the arm (a lost-limb debuff, heavy bleeding, no
/// two-handed guns). Its tells: a small twitch, and a name that's a little wrong. Left lying it bites whoever reaches for it.
/// The room it got out of: an airlock, a bare concrete cell, a fireproof lockbox standing open and empty.
/// </summary>
public sealed class Scp101 : AnnexModule
{
    public override string Number => "101";
    public override string Title => "Hungry Bag";
    public override string ObjectClass => "Euclid";
    public override float Width => 8f;
    public override float Depth => 12f;
    public override int EntranceKey => 3;

    const float H = 3.2f, Lock = 3.6f, BiteChance = 0.25f;
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static readonly Vector3 BoxAt = new(0, 0.62f, 9.4f), PanelAt = new(-1.55f, 1.35f, Lock - WallT / 2);

    /// <summary>Its names: each a storage item's, slightly wrong.</summary>
    public static readonly (string name, string like, string temp)[] Forms =
        { ("Clipbroad", "Clipboard", "clipboard"), ("Walllet", "Wallet", "wallet"), ("Medicinal Bag", "Medical Bag", "medbag"), ("Bandoleer", "Bandolier", "bandolier") };
    public static bool Is(ItemInstance? d) => d != null && ItemFactory.Hungry.Contains(d.Template.Name);

    public static void RegisterItems()
    {
        foreach (var (name, like, temp) in Forms)
            if (ItemTemplates.All.Find(t => t.Name == like && t.TempName == temp) is { } o)
            {
                var t = ItemTemplates.Register(name, temp, o.ObjPath, o.InvImgPath, o.ImgPath, o.Scale, o.TexPath, o.Anim ? 1 : 0);
                t.InvImg2Path = o.InvImg2Path; t.Sound = o.Sound; t.Color = o.Color; t.TexFlags = o.TexFlags;
                ItemFactory.Hungry.Add(name);
            }
    }

    /// <summary>This player has lost an arm to it.</summary>
    public static bool ArmLost;
    bool _armed;                           // it was put down by someone, and is waiting
    float _twitchT = 70 * 8, _snapT, _scan = -1, _rustleT = 70 * 40;
    bool? _force;
    DoorNode _inner = null!;
    Label3D _panel = null!;
    ItemNode? _bag;
    float _yaw0;

    public override (Vector3 eye, Vector3 at) Photo => (BoxAt with { Y = 0 } + new Vector3(-0.75f, 0, -1.45f), BoxAt + new Vector3(0, 0.3f, -0.1f));
    public override float? PhotoFov => 34;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        Partition(new Vector3(-hw, 0, Lock), new Vector3(hw, 0, Lock), H, wall, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        _inner = Door(new Vector3(0, 0, Lock), 0, locked: true);
        // the door's own button works the airlock as the panel does (user 2026-12-22: "airlock door says its locked")
        _inner.UseHook = _ =>
        {
            if (!_inner.Locked) return false;
            if (_scan < 0) { StartScan(); Say("The airlock starts its cycle. Stand still.", 4); }
            else Say("The airlock is still cycling.", 2);
            return true;
        };
        Kit.Light(new Vector3(0, H - 0.15f, 1.9f), new Color(1f, 0.85f, 0.65f), 0.9f, 6);
        Kit.Light(new Vector3(0, H - 0.15f, 8.9f), new Color(0.95f, 0.98f, 1f), 1.5f, 10);

        // the airlock's scanner: a panel by the inner door
        _panel = Kit.Readout(PanelAt + new Vector3(0, 0, -0.061f), 180, 0.36f, 0.24f, new Color(1f, 0.75f, 0.3f), 34);
        ClickBox(PanelAt + new Vector3(0, 0, -0.04f), new Vector3(0.21f, 0.16f, 0.03f), 1.5f, StartScan, () => _scan < 0);
        Kit.Plate("AIRLOCK 101\nOPEN BAGS FOR SCAN. ONE PERSON AT A TIME.", new Vector3(2.2f, 1.6f, Lock - WallT / 2 - 0.004f), 180, 1.05f, AnnexPlates.Style.Caution);

        // the cell: the lockbox on a steel bench, open, empty; the waste carts; the rota
        Kit.Box(new Vector3(0, 0.6f, 9.4f), new Vector3(1.3f, 0.04f, 0.8f), AnnexModels12.Steel, 1f, true);
        foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) Kit.Box(new Vector3(x * 0.58f, 0.29f, 9.4f + z * 0.34f), new Vector3(0.05f, 0.58f, 0.05f), AnnexModels12.Dark, 1f, false);
        Kit.Volume(new Vector3(0, 0.3f, 9.4f), new Vector3(1.3f, 0.6f, 0.8f));
        Model("lockbox101", BoxAt, 0, true);
        Kit.Plate("SCP-101\nFIREPROOF - KEEP LOCKED", new Vector3(0, 2.0f, Depth - 0.004f), 180, 0.6f, AnnexPlates.Style.Steel);
        Model("cart101", new Vector3(-2.9f, 0, 6.2f), 20, true); Model("cart101", new Vector3(-2.7f, 0, 8.3f), -12, true); Model("cart101", new Vector3(2.9f, 0, 10.6f), 95, true);
        Decal(new Vector3(0.7f, 0, 8.3f), 0.55f); Decal(new Vector3(0.35f, 0, 6.6f), 0.35f); Decal(new Vector3(0.1f, 0, 5.0f), 0.25f);
        Model("desk", new Vector3(3.0f, 0, 5.0f), 180, true);
        Doc("Document SCP-101", DocText, new Vector3(2.8f, 0.79f, 5.05f));
        Doc("SCP-101 Disposal Rota", Rota, new Vector3(3.35f, 0.79f, 5.0f));

        // the waste hatch, the tongs, the response cabinet, the marked floor, pipes along the ceiling
        Model("hatch101", new Vector3(-hw + 0.001f, 0, 10.4f), -90);
        Kit.Plate("WASTE IN\nHATCH SHUT BEFORE BAG OPEN", new Vector3(-hw + 0.004f, 1.85f, 10.4f), 90, 0.7f, AnnexPlates.Style.Caution);
        Model("tongs101", new Vector3(1.9f, 0, Depth - 0.001f), 0);
        Kit.Plate("USE THE TONGS", new Vector3(1.9f, 2.08f, Depth - 0.004f), 180, 0.55f, AnnexPlates.Style.Danger);
        Model("kit101", new Vector3(hw - 0.001f, 0, 7.4f), 90);
        var yel = AnnexMesh.Solid(new Color(0.6f, 0.46f, 0.08f), 0.92f); var blk = AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.06f), 0.95f);
        for (int i = 0; i < 12; i++) foreach (int s in new[] { -1, 1 })
            {
                Kit.Box(new Vector3(-1.65f + i * 0.3f, 0.005f, 9.4f + s * 1.35f), new Vector3(0.295f, 0.006f, 0.12f), i % 2 == 0 ? yel : blk, 1f, false);
                if (i < 8) Kit.Box(new Vector3(s * 1.72f, 0.0065f, 9.4f - 1.125f + i * 0.32f), new Vector3(0.12f, 0.006f, 0.315f), i % 2 == 0 ? yel : blk, 1f, false);
            }
        foreach (var (x, rr) in new[] { (-3.6f, 0.07f), (-3.38f, 0.045f), (3.62f, 0.09f) })
        {
            AnnexMesh.Cyl(Root, new Vector3(x, H - 0.22f, (Lock + Depth) / 2 + 0.07f), rr, Depth - Lock - 0.16f, x > 0 ? AnnexModels12.Dark : AnnexModels12.Steel, new Vector3(90, 0, 0), 16);
            foreach (float z in new[] { 5.2f, 7.8f, 10.6f }) AnnexMesh.Torus(Root, new Vector3(x, H - 0.22f, z), rr + 0.012f, 0.014f, AnnexModels12.Dark, new Vector3(90, 0, 0));
        }
        Kit.Light(new Vector3(-1.2f, H - 0.15f, 5.2f), new Color(0.95f, 0.98f, 1f), 0.7f, 6);
        SpawnBag();
        Inventory.Stored += OnStored;
        Inventory.Dropped += OnDropped;
        AnnexEffects.CuredAll += () => { if (ArmLost) { ArmLost = false; Say("Pins and needles, in fingers you haven't got. Then you have got them. Your arm is whole again.", 6); } };
        AnnexEffects.Debuffs.Add(() => ArmLost ? ("arm", "Lost arm", true, -1) : null);
    }

    void Decal(Vector3 at, float size)
    {
        var b = ToBlitz(W(at + Vector3.Up * 0.006f));
        Decals.Spawn(A.GetParent(), 3, b, 90, Rand(0, 360), 0, size, 0.9f);
    }

    /// <summary>Once in the facility: beside some other loot well away from here. In the test wing, on the floor of the airlock.</summary>
    void SpawnBag()
    {
        if (Annex.PhotoMode) { _bag = Item(Forms[2].Item1, Forms[2].Item3, BoxAt + new Vector3(0, 0.2f, -0.02f)); return; }
        var (name, _, temp) = Forms[Rand(0, Forms.Length - 1)];
        var spots = A.InGrid ? Facility.Items.Where(i => !i.Data.Picked && i.Data.TempName is "firstaid" or "bat" or "wallet" or "clipboard" or "gasmask" or "radio" && i.GlobalPosition.DistanceTo(Root.GlobalPosition) > 30).ToList() : new();
        if (spots.Count == 0) { _bag = Item(name, temp, new Vector3(2.4f, 0.05f, 2.2f)); return; }
        var at = spots[Rand(0, spots.Count - 1)].GlobalPosition;
        var b = ToBlitz(at + new Vector3(0.12f, 0.06f, 0.1f));
        _bag = Facility.SpawnItem(name, temp, b.X, b.Y, b.Z);
        if (Log) GD.Print($"[101] the bag is a {name} at {at:0.0}");
    }

    ItemNode? Bag()
    {
        if (_bag != null && GodotObject.IsInstanceValid(_bag) && !_bag.IsQueuedForDeletion()) return _bag;
        return _bag = Facility.Items.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && !i.IsQueuedForDeletion() && Is(i.Data));
    }

    // ---------------------------------------------------------------- the bite

    void OnStored(Inventory inv, ItemNode item, ItemNode box)
    {
        if (!Is(box.Data)) return;
        if (!(_force ?? Rng.NextDouble() < BiteChance)) { if (Log) GD.Print($"[101] took {item.Data.Name}, no bite"); return; }
        // what was in the hand goes with it
        for (int i = 0; i < box.Data.SecondInv.Length; i++) if (box.Data.SecondInv[i] == item.Data) box.Data.SecondInv[i] = null;
        if (inv.OtherOpen == box) inv.RefreshOther();
        inv.Forget(item);
        AnnexVoid.RemoveItem(A, item);
        Bite(inv.Player, box, true);
        // it drops out of the hand that isn't there any more
        if (inv.OtherOpen == box) inv.CloseContainer();
        inv.CloseForUse(); inv.SelectedItem = null;
        inv.DropItem(box);
    }

    void Bite(PlayerController p, ItemNode bag, bool storing)
    {
        using var _ = Players.FocusOn(p);
        Sfx.Play2D(Root, AnnexMesh.AssetPath("bite101.wav"), 1f);
        Sfx.Play2D(Root, "SFX\\Character\\D9341\\Damage2.ogg", 1f);
        p.CameraShake = Mathf.Max(p.CameraShake, 9);
        NpcHuman.Noise(p.GlobalPosition, 14);
        if (Log) GD.Print($"[101] bit player {p.Slot}{(ArmLost ? " again" : "")}");
        if (ArmLost)
        {
            p.Injuries += 2.2f; p.Bloodloss += 25;
            p.DeathMsg = "Subject D-9341 was found missing both arms, beside what appeared to be a lost item of property. It has been recovered. Do not put anything in it.";
            Say("It snaps shut on what's left of your sleeve and pulls. You tear free, barely.", 5);
            return;
        }
        ArmLost = true;
        p.Injuries += 2.6f; p.Bloodloss += 15;
        p.DeathMsg = "Subject D-9341 bled to death from the loss of one arm at the shoulder. The item of property found beside the body has been recovered. Do not put anything in it.";
        Say(storing ? "The opening is full of teeth. It closes on your arm, there's a jerk, and then there's no weight on that side at all." : "You reach for it and it opens first. Teeth, all the way round. Your arm is gone to the shoulder.", 7);
    }

    void OnDropped(ItemNode item) { if (Is(item.Data)) { _bag = item; _armed = true; _snapT = 70 * 1.5f; _yaw0 = item.Rotation.Y; } }

    bool _was = true;
    public override void Tick(float ft)
    {
        Airlock(ft);
        if (Annex.PhotoMode || Bag() is not { } b) return;
        _snapT -= ft;
        // someone just picked it up
        if (b.Data.Picked)
        {
            if (!_was && _armed)
            {
                _armed = false;
                foreach (var p in Players.All)
                    using (Players.FocusOn(p))
                        if (Inv.Slots.Contains(b) && (_force ?? Rng.NextDouble() < BiteChance)) { Bite(p, b, false); Inv.DropItem(b); }
            }
            _was = true;
            // carried: now and then it moves
            if ((_rustleT -= ft) <= 0) { _rustleT = 70 * Rnd(50, 110); foreach (var p in Players.All) using (Players.FocusOn(p)) if (Inv.Slots.Contains(b) && !Player.CantHear) Sfx.Play2D(Root, AnnexMesh.AssetPath("rustle097.wav"), 0.25f); }
            return;
        }
        if (_was) _yaw0 = b.Rotation.Y;
        _was = false;
        // the twitch
        float t0 = _twitchT; _twitchT -= ft;
        if (_twitchT < 0)
        {
            float k = -_twitchT / 26f;
            b.Rotation = new Vector3(0, _yaw0 + (k < 1 ? Mathf.Sin(k * Mathf.Pi * 3) * 0.13f * (1 - k) : 0), 0);
            if (t0 >= 0) Sound(AnnexMesh.AssetPath("rustle097.wav"), L(b.GlobalPosition), 5, 0.3f);
            if (k >= 1) _twitchT = 70 * Rnd(9, 22);
        }
        if (!_armed || _snapT > 0) return;
        foreach (var h in NpcHuman.All.ToList())
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || h.KnockedOut > 0 || !h.Visible || h.GlobalPosition.DistanceTo(b.GlobalPosition + Vector3.Up * 0.64f) > 0.85f) continue;
            _snapT = 70 * 25;
            Sound(AnnexMesh.AssetPath("bite101.wav"), L(b.GlobalPosition), 14);
            SayNear(b, $"{h.DisplayName} bends down for the {Forms.First(f => f.name == b.Data.Template.Name).like.ToLowerInvariant()}. It opens, and takes the hand, and the arm.", 5);
            h.Hurt(65); h.Fear = 100;
            NpcHuman.Noise(b.GlobalPosition, 14);
            if (Log) GD.Print($"[101] bit {h.Name} hp {h.Health:0}");
            break;
        }
    }

    public override void PlayerTick(float ft)
    {
        if (!ArmLost) return;
        if (Player.KillTimer < 0) { ArmLost = false; return; }
        // both hands are needed for a gun: it goes back in the pocket
        if (Inv.SelectedItem is { } s && Guns.IsGun(s.Data.TempName) && !Inv.InvOpen) { Inv.SelectedItem = null; Say("You can't hold it up and pull the trigger with one arm.", 3); }
        AnnexEffects.SpeedThisTick(0.92f);
    }

    // ---------------------------------------------------------------- the airlock

    void StartScan()
    {
        _scan = 0;
        Sound("SFX\\Interact\\Button.ogg", PanelAt, 5);
        if (Entrance != null) { Entrance.Open = false; Entrance.Locked = true; }
        _inner.Locked = false; _inner.Open = false; _inner.Locked = true;
        Sound("SFX\\General\\Hiss.ogg", new Vector3(0, 2.4f, 1.8f), 10, 0.7f);
    }

    void Airlock(float ft)
    {
        if (_scan < 0) { _panel.Text = "AIRLOCK 101\n\nPRESS HERE OR\nTHE DOOR BUTTON"; return; }
        _scan += ft / 70f;
        bool inside = Players.All.Any(p => { var l = L(p.GlobalPosition); return Mathf.Abs(l.X) < Width / 2 && l.Z > 0 && l.Z < Lock; });
        _panel.Text = _scan < 6 ? $"SCANNING\n{new string('|', (int)(_scan * 2))}\nSTAND STILL" : "NOTHING\nALIVE BUT YOU\n\nDOOR OPEN";
        if (_scan >= 6 && _inner.Locked && inside || _scan >= 6 && _inner.Locked)
        {
            _inner.Locked = false; _inner.Open = true;
            Sound("SFX\\Interact\\ScannerUse1.ogg", PanelAt, 6);
            if (Entrance != null) Entrance.Locked = false;   // the way out is never shut on anyone
        }
        if (_scan > 14) _scan = -1;
    }

    public override string[] Afflictions => new[] { "ArmLost" };
    public override void SaveLive(Dictionary<string, string> into) => into["Annex101.s"] = $"{(_armed ? 1 : 0)}{(_inner.Open ? 1 : 0)}";
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (from.TryGetValue("Annex101.s", out var s) && s.Length == 2) { _armed = s[0] == '1'; if (s[1] == '1') { _inner.Locked = false; _inner.Open = true; } }
        if (Entrance != null) Entrance.Locked = false;   // (saved in the middle of a cycle)
        _bag = null;
    }
    public override string Describe() => $"bag {Bag()?.Data.Name ?? "-"} armed {_armed} arm lost {ArmLost} scan {_scan:0.0}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 12;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 101 {arg}: {s}");
        _tst++;
        ItemNode Form(int i) { _bag = Item(Forms[i].name, Forms[i].temp, new Vector3(-1, 0.1f, 2)); return _bag; }
        switch (arg)
        {
            // store: each of the four forms takes what its kind takes, 25 slots, no bite
            case "store":
                _force = false;
                if (_tst > 4) break;
                var (n, _, temp) = Forms[_tst - 1];
                var box = Form(_tst - 1); Inv.PickItem(box);
                var (inm, itm) = temp switch { "clipboard" => ("Document SCP-101", "adoc"), "wallet" => ("Level 1 Key Card", "key1"), "medbag" => ("First Aid Kit", "firstaid"), _ => (Guns.MagName, Guns.Mag) };
                var it = Item(inm, itm, new Vector3(1, 0.1f, 2)); Inv.PickItem(it); Inv.Combine(it, box);
                P($"{n}: slots {box.Data.InvSlots}, holds {Inventory.Contents(box.Data).Count()}, still in hand {Inv.Slots.Contains(it)}, arm lost {ArmLost}");
                Inv.DropItem(box);
                break;
            // open: as a bandolier, opened (its slots on the screen)
            case "open":
                if (_tst != 1) break;
                _force = false;
                var bn = Form(System.Array.FindIndex(Forms, f => f.temp == Guns.Bandolier)); Inv.PickItem(bn);
                Inv.ToggleInventory(); Inv.OpenContainer(bn);
                P($"slots {bn.Data.InvSlots}");
                break;
            // bite: something put in, and it bites
            case "bite":
                if (_tst == 1) { _force = true; var bx = Form(1); Inv.PickItem(bx); var c = Item("Level 1 Key Card", "key1", new Vector3(1, 0.1f, 2)); Inv.PickItem(c); Inv.Combine(c, bx); P($"arm lost {ArmLost} injuries {Player.Injuries:0.0} blood {Player.Bloodloss:0} bag dropped {!bx.Data.Picked} holds {Inventory.Contents(bx.Data).Count()}"); }
                if (_tst == 3) { var g = Item(Guns.P90Name, Guns.P90, new Vector3(1, 0.1f, 2)); Inv.PickItem(g); Inv.SelectedItem = g; }
                if (_tst == 4) P($"gun in hand {Inv.SelectedItem != null}");
                if (_tst == 5) { AnnexEffects.CureAll(Player); P($"cured: arm lost {ArmLost}"); }
                break;
            // trap: dropped by the player; a Class-D walks up to it, then the player picks it up
            case "trap":
                if (_tst == 1) { _force = true; var bx = Bag()!; Inv.PickItem(bx); Inv.DropItem(bx); bx.GlobalPosition = W(new Vector3(-2, 0.1f, 2)); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(0.5f, 0, 2), 0, "D-1010"); _tn.Compel(W(new Vector3(-2, 0, 2))); }
                if (_tst == 7) { P($"npc hp {_tn!.Health:0} dead {_tn.IsDead}"); Inv.PickItem(Bag()!); }
                if (_tst == 9) P($"picked up: arm lost {ArmLost}, bag carried {Bag()?.Data.Picked}");
                break;
            case "scan": if (_tst == 1) _inner.Use(Inv); if (_tst == 2) { P($"button pressed: scan {_scan:0.0} inner locked {_inner.Locked}"); } if (_tst == 10) P($"inner open {_inner.Open}, entrance locked {Entrance?.Locked}"); break;
            case "arm": ArmLost = true; break;
        }
    }

    const string DocText = @"Item #: SCP-101

Object Class: Euclid

Special Containment Procedures: SCP-101 is to be kept shut in a fireproof lockbox, in a concrete cell behind a double-door airlock. Both doors are never to be open at once. Everyone who leaves is to be searched, and is to open every bag, case and wallet they carry in front of the Level 2 guards. An item nobody recognises is to be treated as SCP-101.

SCP-101 may be used to dispose of waste, under supervision, with tongs.

Description: SCP-101 is a living thing in the shape of a bag. It was recovered in 1979 as a paper bank bag. Since then it has been seen as a briefcase, a rucksack, a purse and a doctor's bag. It changes when nobody is looking at it, always into something a person would pick up and put things in.

Inside the opening are thirty-two teeth, each about 10 cm long, and a tongue. SCP-101 does not have to bite, and most of the time it does not. No limit to what it can hold has been found.

Not everything put into SCP-101 comes back.

Tells: it moves slightly when it believes it is not watched. Its labels, where it has any, are nearly right.";

    const string Rota = @"SCP-101 DISPOSAL ROTA

Mon - Kitchen. TONGS.
Tue - Labs 4 to 9. TONGS.
Wed - nobody. It bit on Tuesday.
Thu - Medical waste. Two people: one holds the bag open with the frame, one uses the TONGS.
Fri - ██████ to cover for D██████ (hand).

Whoever left the lockbox open on Friday: it isn't in there. It isn't in the cell. I have counted three medical bags on this floor and we were issued two.

Look at what's written on things before you put your hand in them.";
}
