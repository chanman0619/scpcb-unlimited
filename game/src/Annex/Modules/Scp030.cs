using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-030 "The Homunculus" ("Ariel"). A modified humanoid cell kept like a child's study: small
/// furniture, a bookshelf of nothing later than 1623, blackout curtains, and a dimmer switch by
/// the door (the article: staff can kill the lights from outside to render it inert). Ariel is
/// polite and archaic, and a fine natural philosopher: give it the parts and it makes things. Copper
/// wire, a battery and a violet crystal make a UV lamp (light that counts for SCP-017 and for
/// Ariel itself); a cup of anything, or a first aid kit, makes a tincture that eases SCP-028's
/// migraines and SCP-021's pain. Ask for something forbidden and it will make it - and security
/// will come to see why. You can carry Ariel (it is heavy for its size); in the dark it goes
/// still in your arms until the light comes back. If the breach killed the lights, it is found
/// frozen at its desk until somebody turns the dimmer up.
/// </summary>
public sealed class Scp030 : AnnexModule
{
    public override string Number => "030";
    public override string Title => "The Homunculus";
    public override string ObjectClass => "Safe";
    public override float Width => 7f;
    public override float Depth => 8f;
    public override int EntranceKey => 2; // no level in the article: Safe, Level 2

    const float H = 2.8f;
    static readonly Vector3 DeskAt = new(-1.2f, 0, 5.6f);
    static readonly Vector3 DimmerAt = new(-2.4f, 1.25f, WallT + 0.02f); // well clear of the door's keycard reader (user 2026-12-11)
    Node3D _ariel = null!;
    OmniLight3D[] _lights = null!;
    int _dimmer = 2;           // 0 off, 1 low, 2 full
    bool _carried, _frozenSaid, _askedForbidden;
    float _awakeT;
    ItemNode? _held; bool _copy;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.6f, 0, 2.0f), new Vector3(-1.0f, 0.6f, DeskAt.Z));
    public override float? PhotoFov => 55;

    public override void Build()
    {
        NpcHuman.StationPlanners["030"] = PlanAriel;   // NPCs bring Ariel things too (user 2026-12-20)
        var wall = AnnexKit.Mat("whitewall.jpg", new Color(0.92f, 0.88f, 0.78f));
        var wood = AnnexKit.Mat("wood.jpg", new Color(0.55f, 0.38f, 0.24f));
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        _lights = new[]
        {
            Kit.Light(new Vector3(-0.8f, H - 0.15f, 5.0f), new Color(1f, 0.92f, 0.78f), 1.0f, 7),
            Kit.Light(new Vector3(0.8f, H - 0.15f, 2.4f), new Color(1f, 0.92f, 0.78f), 0.8f, 6),
        };
        // a rug, a child's desk and stool, a little bed, the bookshelf
        Kit.Box(new Vector3(-0.6f, 0.006f, 5.0f), new Vector3(2.6f, 0.01f, 2.2f), AnnexMesh.Solid(new Color(0.3f, 0.2f, 0.32f), 1f), 1f, false);
        Kit.Box(DeskAt + new Vector3(0, 0.52f, 0.4f), new Vector3(1.0f, 0.04f, 0.55f), wood, 1f, true);
        foreach (var lx in new[] { -0.45f, 0.45f }) foreach (var lz in new[] { 0.17f, 0.63f })
            Kit.Box(DeskAt + new Vector3(lx, 0.25f, lz), new Vector3(0.05f, 0.5f, 0.05f), wood, 1f, false);
        Kit.Box(DeskAt + new Vector3(0, 0.27f, -0.2f), new Vector3(0.34f, 0.04f, 0.3f), wood, 1f, true); // the stool, under it
        foreach (var lx in new[] { -0.14f, 0.14f }) foreach (var lz in new[] { -0.32f, -0.08f })
            Kit.Box(DeskAt + new Vector3(lx, 0.125f, lz), new Vector3(0.03f, 0.25f, 0.03f), wood, 1f, false);
        Kit.Box(new Vector3(Width / 2 - 0.55f, 0.25f, 6.4f), new Vector3(0.8f, 0.3f, 1.5f), wood, 1f, true); // the bed
        Kit.Box(new Vector3(Width / 2 - 0.55f, 0.43f, 6.4f), new Vector3(0.74f, 0.06f, 1.44f), AnnexMesh.Solid(new Color(0.9f, 0.88f, 0.82f), 1f), 1f, false);
        Model("bookcase", new Vector3(-Width / 2 + 0.35f, 0, 3.2f), -90, true);
        // blackout curtains over a painted "window" on the back wall
        var curtain = AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.1f), 1f);
        for (int i = 0; i < 7; i++)
            Kit.Box(new Vector3(1.0f + (i - 3) * 0.26f, 1.5f, Depth - WallT - 0.06f - (i % 2) * 0.03f), new Vector3(0.25f, 2.2f, 0.03f), curtain, 1f, false);
        Kit.Box(new Vector3(1.0f, 2.65f, Depth - WallT - 0.08f), new Vector3(2.0f, 0.03f, 0.03f), AnnexMesh.Solid(new Color(0.6f, 0.5f, 0.3f), 0.5f, 0.5f), 1f, false);

        // the dimmer by the door (the article: up to 2000 lumens)
        Kit.Box(DimmerAt, new Vector3(0.1f, 0.14f, 0.03f), AnnexMesh.Solid(new Color(0.85f, 0.83f, 0.78f), 0.6f), 1f, false);
        AnnexMesh.Cyl(Root, DimmerAt + new Vector3(0, 0, 0.025f), 0.022f, 0.02f, AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.2f), 0.5f), new Vector3(90, 0, 0), 14);
        Click(DimmerAt, 1.4f, Dimmer);
        Kit.Plate("SCP-030 LIGHT\n(DIMMER)", DimmerAt + new Vector3(0, 0.22f, -0.015f), 0, 0.3f, AnnexPlates.Style.Steel);

        // Ariel at its desk
        _ariel = new Node3D { Name = "Ariel" };
        Root.AddChild(_ariel);
        AtDesk();
        // clicked by looking anywhere on its body: the node is at its feet once it stands on the floor, and a
        // point there could hardly be aimed at (user 2026-12-11: "cannot be picked up or interacted with after
        // being put down")
        var talk = Click(_ariel, 2.2f, () => { _copy = false; Talk(); }, () => !_carried);
        talk.Half = new Vector3(0.4f, 1.0f, 0.4f);
        talk.Roams = true;   // set down out in the halls, the room's click list is no longer checked (2026-12-14)

        Item("Copper Wire", "wire030", DeskAt + new Vector3(0.3f, 0.56f, 0.5f));
        Item("Violet Crystal", "crystal030", new Vector3(-Width / 2 + 0.35f, 1.25f, 3.4f));
        Doc("Document SCP-030", DocText, new Vector3(Width / 2 - 0.5f, 0.02f, 1.2f));
        Doc("Consultation Request 030-17", Request, DeskAt + new Vector3(-0.3f, 0.56f, 0.45f));
        // the breach sometimes kills the lights: Ariel is found frozen at the desk
        if (Rng.Next(2) == 0 && !Annex.PhotoMode) _dimmer = 0;
        ApplyDimmer();
    }

    // ---------------------------------------------------------------- where Ariel is

    bool _atDesk = true;

    void Pose(bool seated)
    {
        foreach (var c in _ariel.GetChildren()) c.QueueFree();
        var body = new Node3D(); _ariel.AddChild(body);
        AnnexModels5.Ariel(body, 3.2f, seated); Sent(body);
    }

    void AtDesk()
    {
        _atDesk = true;
        _ariel.Position = DeskAt + new Vector3(0, 0.29f, -0.2f);
        _ariel.RotationDegrees = new Vector3(0, 180, 0);
        Pose(true);
    }

    /// <summary>Put down (dropped from the inventory): Ariel stands up where it landed, at its own size again.</summary>
    void PutDownAt(Vector3 global)
    {
        _atDesk = false;
        // in front of the player, on the floor where they are
        if (GetCam() is { } cam)
        {
            var fwd = -cam.GlobalBasis.Z; fwd.Y = 0;
            if (fwd.LengthSquared() > 1e-4f) global = new Vector3(Player.GlobalPosition.X, global.Y, Player.GlobalPosition.Z) + fwd.Normalized() * 0.8f;
        }
        // stand him on the floor (user 2026-12-11: he floated - the drop point is at the player's hand height)
        var from = new Vector3(global.X, Player.GlobalPosition.Y + 0.5f, global.Z);
        var hit = Root.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, from + Vector3.Down * 6f));
        global.Y = hit.Count > 0 ? ((Vector3)hit["position"]).Y : Player.GlobalPosition.Y - 1.1f;
        var l = L(global);
        _ariel.Position = new Vector3(l.X, l.Y, l.Z);
        if (ScpcbD.Core.CmdArgs.All.Contains("--annexlog")) GD.Print($"[030] set down at y {global.Y:0.00} (player {Player.GlobalPosition.Y:0.00}, floor hit {hit.Count > 0})");
        var toPlayer = L(Player.GlobalPosition) - _ariel.Position;
        _ariel.Rotation = new Vector3(0, Mathf.Atan2(-toPlayer.X, -toPlayer.Z) + Mathf.Pi, 0);
        Pose(false);
        _ariel.Visible = true;
    }

    Camera3D? GetCam() => Player.Camera;   // (co-op: the one putting it down's view)

    void Dimmer()
    {
        _dimmer = (_dimmer + 1) % 3;
        Sound("SFX\\General\\LightSwitch.ogg", DimmerAt, 4);
        ApplyDimmer();
        Say(_dimmer switch { 0 => "You turn the dimmer down to nothing. The room goes black.", 1 => "You turn the dimmer up a little. A low amber glow.", _ => "You turn the dimmer all the way up." }, 3);
        if (_dimmer > 0 && !_carried && _awakeT <= 0) { _awakeT = 1; Say("At the little desk, Ariel blinks, and draws a long breath. \"Ah. Light. I thank thee.\"", 5); }
    }

    void ApplyDimmer()
    {
        _lights[0].LightEnergy = _dimmer == 0 ? 0 : _dimmer == 1 ? 0.35f : 1.0f;
        _lights[1].LightEnergy = _dimmer == 0 ? 0 : _dimmer == 1 ? 0.25f : 0.8f;
        foreach (var l in _lights) l.Visible = _dimmer > 0;
    }

    /// <summary>Awake: in its lit room, or carried where there is light (a UV lamp counts).</summary>
    bool Awake()
    {
        if (!_carried)
        {
            if (_atDesk || (Mathf.Abs(_ariel.Position.X) < Width / 2 && _ariel.Position.Z > 0 && _ariel.Position.Z < Depth && _ariel.Position.Y > -1 && _ariel.Position.Y < H)) return _dimmer > 0;
            return AnnexWorld.LightAt(A, _ariel.GlobalPosition + Vector3.Up * 0.8f) > 0.05f;
        }
        if (HasUv()) return true;
        var inMod = A.Modules.FirstOrDefault(m => m.Root != null && m.PlayerInside);
        if (inMod == null) return true; // the facility's halls are lit
        if (inMod == this) return _dimmer > 0;
        return AnnexWorld.LightAt(A, Player.GlobalPosition + Vector3.Up) > 0.05f;
    }

    bool HasUv() => Inv.Slots.Any(s => s?.Data.TempName == "uvlamp030");

    public override void Tick(float ft)
    {
        // the UV lamp lights the annex's dark (SCP-017 shies from it)
        AnnexWorld.UvAt = HasUv() ? Player.GlobalPosition + Vector3.Up : null;
        if (_held != null && !Inv.Slots.Contains(_held))
        {
            // dropped: no longer a doll-sized item - Ariel stands up where it landed, its real size (user 2026-12-11)
            var h = _held; _held = null; _carried = false;
            if (GodotObject.IsInstanceValid(h) && !h.IsQueuedForDeletion())
            {
                PutDownAt(h.GlobalPosition);
                Inv.WorldItems.Remove(h); h.QueueFree();
                Say("You set Ariel down. It shakes out its sleeves and stands, no taller than a small child. \"I thank thee.\"", 4);
            }
            else AtDesk();
            _ariel.Visible = true;
        }
        if (Inv.TradeSlots == _box && !Inv.InvOpen) Inv.EndTrade();
        if (_work > 0)
        {
            // Ariel at work: small hammer taps, a file, thread drawn and snipped, glass and a cork - by hand
            float before = _work;
            _work -= ft;
            float done = WorkLen - _work;
            string[] seq = { "craft030_hammer.wav", "craft030_rasp.wav", "craft030_thread.wav", "craft030_clink.wav" };
            if (_workSfx < seq.Length && done >= _workSfx * 1.4f * 70)
                Sound(AnnexMesh.AssetPath(seq[_workSfx++]), _ariel.Position + Vector3.Up * 0.6f, 7, 0.9f);
            if (_work <= 0) { Sound(AnnexMesh.AssetPath("craft030_done.wav"), _ariel.Position + Vector3.Up * 0.6f, 7, 0.7f); Finish(); }
        }
        if (_carried)
        {
            AnnexEffects.SpeedThisTick(0.6f); // heavy for its size: a slow walk, and running too (user 2026-12-11)
            bool awake = Awake();
            if (!awake && !_frozenSaid) { _frozenSaid = true; Say("Ariel goes rigid in your arms, cold as a doll. It's too dark.", 4); }
            if (awake && _frozenSaid) { _frozenSaid = false; Say("Ariel stirs against your shoulder. \"The light returneth. Where are we, friend?\"", 4); }
        }
    }

    void Talk()
    {
        if (!Awake()) { Say(_dimmer == 0 ? "Ariel sits frozen at its little desk, eyes open, not breathing. The room is dark." : "Ariel doesn't move.", 4); return; }
        A.Ui.ShowDialog("",
            _carried ? "Ariel: \"Yes, friend? I am at thy service, though I confess I prefer my desk.\"" : "Ariel sets down its quill and rises a little on its stool. \"Good morrow. Thou art not of the usual staff, I think. Hast thou come for counsel, or for craft?\"",
            new[] { "Who are you?", "What canst thou make?", "Exchange items", "Make something that burns brighter than the sun.", _copy ? "Put the copy away" : _carried ? "Put Ariel back at its desk" : "Pick Ariel up and take it along", "Leave" },
            Pick);
    }

    void Pick(int i)
    {
        switch (i)
        {
            case 0:
                A.Ui.ShowDialog("", "Ariel: \"I was made in a glass vessel, in the year of our Lord sixteen hundred and three, by a learned gentleman whose name I am sworn not to speak. I read; I reason; I make. Thy Foundation lets me read nothing writ after 1623, which I count a great unkindness, though a polite one.\"", new[] { "Back" }, _ => Talk());
                break;
            case 1:
                A.Ui.ShowDialog("", "Ariel: \"Put what thou wilt in my three boxes, and I shall make of it what can be made. Copper wire, a cell of stored lightning and my violet crystal make a lamp of the invisible light. A cup, or thy physician's box, makes a tincture. Two keys of one rank I can make into one of the next. Plate of metal stiffens a vest or a mask; a cell quickens thy little machines. Try me.\"", new[] { "Back" }, _ => Talk());
                break;
            case 2: OpenExchange(); break;
            case 3:
                if (!_askedForbidden)
                {
                    _askedForbidden = true;
                    A.Ui.ShowDialog("", "Ariel: \"Ah. The white metal that burneth like the sun. I know it well, and I know thy masters forbid it me. Ask again and I shall do it - but they will come to see what I have made.\"", new[] { "Back" }, _ => Talk());
                }
                else Forbidden();
                break;
            case 4:
                if (_copy) break;
                if (_carried) PutBack(); else PickUp();
                break;
        }
    }

    void PickUp()
    {
        var it = Item("SCP-030", "scp030", L(Player.GlobalPosition) + Vector3.Up * 0.5f);
        Inv.PickItem(it);
        if (!Inv.Slots.Contains(it)) { it.QueueFree(); Say("Your hands are too full to carry Ariel.", 4); return; }
        _held = it; _carried = true; _ariel.Visible = false;
        Say("You lift Ariel off its stool. It's much heavier than it looks, and holds on to your collar with both hands.", 5);
    }

    void PutBack()
    {
        if (_held != null) Inv.RemoveItem(_held);
        _held = null; _carried = false; _ariel.Visible = true;
        AtDesk();
        Say("You set Ariel back at its desk. It smooths its gown and picks up the quill. \"I thank thee.\"", 4);
    }

    bool Near => _carried || DistTo(_ariel.Position) < 2.2f;   // also where it was set down outside its room

    public override bool UseItem(ItemNode item)
    {
        string t = item.Data.TempName;
        if (t == "scp030")
        {
            Inv.SelectedItem = null;
            _copy = _held != item;   // (a copy off SCP-038 talks and works too)
            Talk(); return true;
        }
        if (t == "tincture030")
        {
            Inv.RemoveItem(item); Inv.SelectedItem = null;
            Drinks.BlurTimer = 0;
            A.Modules.OfType<Scp028>().FirstOrDefault()?.Soothe();
            A.Modules.OfType<Scp021>().FirstOrDefault()?.Ease();
            Player.Injuries = Mathf.Max(0, Player.Injuries - 0.3f);
            Say("It tastes of cloves and something bitter. The ache behind your eyes melts away.", 5);
            return true;
        }
        if (t is "wire030" or "crystal030" or "bat" or "battery" or "cup" or "firstaid" or "finefirstaid" or "firstaid2")
        {
            if (!Near) { if (t is "wire030" or "crystal030") { Say(t == "wire030" ? "A coil of fine copper wire." : "A small violet crystal. It glows faintly when you hold it to the light.", 4); Inv.SelectedItem = null; return true; } return false; }
            Inv.SelectedItem = null;
            if (!Awake()) { Say("Ariel doesn't respond. It's too dark.", 4); return true; }
            OpenExchange();
            return true;
        }
        if (t == "uvlamp030") { Say("Ariel's lamp. It throws a dim violet glow, and the light it really gives off you can't see.", 5); Inv.SelectedItem = null; return true; }
        return false;
    }

    // ---------------------------------------------------------------- the exchange: three boxes and a recipe table

    /// <summary>Ariel's three boxes (user 2026-12-11: "an inventory transfer where both his inventory which will be 3
    /// boxes only is put next to the players inventory and depending what he is given he will make based off a
    /// combination table of all ingame items, kinda like scp-914").</summary>
    readonly ItemNode?[] _box = new ItemNode?[3];
    float _work;
    int _workSfx;
    const float WorkLen = 70 * 6f;   // long enough to hear the bench
    Recipe? _making;

    void OpenExchange()
    {
        if (!Awake()) { Say("Ariel doesn't respond. It's too dark.", 4); return; }
        if (_work > 0) { Say("Ariel doesn't look up. \"Patience, friend. I am at work.\"", 3); return; }
        Inv.OpenTrade(_box, "ARIEL", ExchangeClosed);
    }

    void ExchangeClosed()
    {
        var given = _box.Where(b => b != null).Select(b => b!).ToList();
        if (given.Count == 0) return;
        var r = Match(given);
        if (r == null)
        {
            Say(given.Count == 1 ? "Ariel turns it over in its hands and sets it in its box. \"I know no better use for this alone.\""
                                 : "Ariel studies them a while, then shakes its head. \"These will not marry. Take them back, or bring me more.\"", 5);
            return;
        }
        _making = r; _work = WorkLen;   // ft is in 70ths of a second
        _workSfx = 0;   // the bench sounds play through the work (Tick), not 914's machine (user 2026-12-11)
        Say(r.Start ?? "Ariel takes them up, and its little hands begin to fly.", 4);
    }

    void Finish()
    {
        if (_npcClient != null) { NpcFinish(); return; }
        var r = _making; _making = null;
        if (r == null) return;
        // the ingredients are spent; whatever else is in the boxes stays there
        var used = new System.Collections.Generic.List<ItemNode>();
        foreach (var need in r.In)
        {
            int i = System.Array.FindIndex(_box, b => b != null && !used.Contains(b) && need(b));
            if (i >= 0) used.Add(_box[i]!);
        }
        if (used.Count < r.In.Length) { Say("Ariel frowns at its empty hands. \"Thou hast taken something back.\"", 4); return; }
        // what was inside anything spent (the wallets' cards) goes into the new one, or back on the bench
        var had = used.SelectMany(u => ScpcbD.Player.Inventory.Contents(u.Data)).ToList();
        foreach (var u in used) { for (int i = 0; i < 3; i++) if (_box[i] == u) _box[i] = null; Inv.WorldItems.Remove(u); u.QueueFree(); }
        foreach (var (name, temp) in r.Out)
        {
            var it = Item(name, temp, _ariel.Position + Vector3.Up * 0.5f);
            int free = Inv.FreeSlot();
            if (free >= 0) Inv.PickItem(it);
            else
            {
                int b = System.Array.IndexOf(_box, null);
                if (b >= 0) { _box[b] = it; it.Data.Picked = true; it.Visible = false; }
            }
        }
        if (had.Count > 0)
        {
            var into = Inv.Slots.Concat(_box).LastOrDefault(n => n != null && n.Data.InvSlots > 0 && r.Out.Any(o => o.name == n.Data.Name));
            var at = (_ariel.GlobalPosition + Vector3.Up * 0.6f) / ScpcbD.Core.Units.BlitzToMeters;
            if (into != null && into.Data.TempName == ScpcbD.Player.StorageClip.Temp) ScpcbD.Player.StorageClip.Absorb(into.Data, had, Inv.WorldItems, new Vector3(at.X, at.Y, -at.Z));
            else if (into != null) ScpcbD.Player.Inventory.MergeContents(into.Data, had, Inv.WorldItems, new Vector3(at.X, at.Y, -at.Z));
            else ScpcbD.Player.Inventory.MergeContents(new ScpcbD.Sim.Items.ItemInstance(), had, Inv.WorldItems, new Vector3(at.X, at.Y, -at.Z));
        }
        Say(r.Done, 6);
        GD.Print($"[030] made {string.Join(", ", r.Out.Select(o => o.temp))}");
        if (r.Forbidden) Forbidden(false);
    }

    // ---------------------------------------------------------------- NPCs at Ariel's desk (user 2026-12-20)
    // Scientists and guards know what Ariel can make from what they carry, and bring it what they need: keycards up a
    // level first, then the navigator, goggles, radio and armour. Class-D hand over whatever's in their pockets and see.

    NpcHuman? _npcClient;
    static readonly bool NpcLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--914npclog") >= 0;

    /// <summary>How much an NPC wants what a recipe makes (0: not worth the trip).</summary>
    static int Worth(Recipe r, HumanRole role)
    {
        if (r.Forbidden) return 0;
        int best = 0;
        foreach (var (_, temp) in r.Out)
        {
            int w = NpcHuman.CardLevelOf(temp) > 0 ? 10 + NpcHuman.CardLevelOf(temp)
                : temp is "nav" ? (role == HumanRole.Scientist ? 8 : 5)
                : temp is "supernv" or "finenvgoggles" ? (role == HumanRole.Guard ? 8 : 5)
                : temp is "fineradio" or "18vradio" or "veryfineradio" ? 4
                : temp is "finevest" or "veryfinevest" or "gasmask3" or "supergasmask" or "hazmatsuit3" ? (role == HumanRole.Guard ? 6 : 3)
                : 0;
            best = Mathf.Max(best, w);
        }
        return best;
    }

    /// <summary>Pack items that would make the recipe (each used once), or null.</summary>
    static System.Collections.Generic.List<ItemNode>? Ingredients(Recipe r, System.Collections.Generic.List<ItemNode> pack)
    {
        var left = new System.Collections.Generic.List<ItemNode>(pack);
        var use = new System.Collections.Generic.List<ItemNode>();
        foreach (var need in r.In)
        {
            var hit = left.FirstOrDefault(n => need(n));
            if (hit == null) return null;
            left.Remove(hit); use.Add(hit);
        }
        return use;
    }

    NpcHuman.StationJob? PlanAriel(NpcHuman h)
    {
        bool dark = _atDesk && _dimmer == 0;   // it sleeps in the dark: the NPC puts the light on first
        if (!GodotObject.IsInstanceValid(Root) || !_atDesk || _carried || _work > 0 || _npcClient != null || _box.Any(b => b != null) || (!dark && !Awake())) return null;
        var door = W(new Vector3(0, 0, 0));
        if (h.GlobalPosition.DistanceTo(door) > 10 || Mathf.Abs(h.GlobalPosition.Y - door.Y) > 2.5f) return null;
        var pack = h.Pack.Where(i => GodotObject.IsInstanceValid(i) && !ScpcbD.World.Guns.IsGun(i.Data.TempName)).ToList();
        if (pack.Count == 0) return null;
        System.Collections.Generic.List<ItemNode>? give = null;
        if (h.Role is HumanRole.Scientist or HumanRole.Guard)
        {
            int bestW = 0;
            foreach (var r in Table)
            {
                int w = Worth(r, h.Role);
                if (w <= bestW || Ingredients(r, pack) is not { } ing) continue;
                bestW = w; give = ing;
            }
        }
        else if (h.Role == HumanRole.ClassD)
        {
            // fumbling: one to three things from its pockets
            var rng = System.Random.Shared;
            give = pack.OrderBy(_ => rng.Next()).Take(1 + rng.Next(Mathf.Min(3, pack.Count))).ToList();
        }
        if (give == null || give.Count == 0) return null;
        var front = W(DeskAt + new Vector3(0, 0, -0.95f)); front.Y = h.GlobalPosition.Y;
        var inside = W(new Vector3(0, 0, 1.3f)); inside.Y = h.GlobalPosition.Y;
        var job = new NpcHuman.StationJob { Name = "030" };
        job.Step(inside, 0, null);
        if (dark)
        {
            var sw = W(DimmerAt + new Vector3(0, 0, 0.7f)); sw.Y = h.GlobalPosition.Y;
            job.Step(sw, 25, n =>
            {
                if (_dimmer == 0)
                {
                    _dimmer = 2; ApplyDimmer(); Sound("SFX\\General\\LightSwitch.ogg", DimmerAt, 4);
                    if (_awakeT <= 0) { _awakeT = 1; SayNear(_ariel, "At the little desk, Ariel blinks, and draws a long breath. \"Ah. Light. I thank thee.\"", 5, 5); }
                    if (NpcLog) GD.Print($"[030npc] {n.Name} turns the light on");
                }
                return true;
            }, W(DimmerAt));
        }
        job.Step(front, 50, n => { HandOver(n, give); return true; }, _ariel.GlobalPosition);
        job.Step(null, 0, n => _npcClient != n || _work <= 0, _ariel.GlobalPosition, WorkLen + 70 * 10);
        job.End = (n, done) => n.StationRest(70 * 400);
        if (NpcLog) GD.Print($"[030npc] {h.Name} ({h.Role}) brings {string.Join(", ", give.Select(i => i.Data.TempName))}");
        return job;
    }

    void HandOver(NpcHuman n, System.Collections.Generic.List<ItemNode> give)
    {
        if (_work > 0 || _npcClient != null || !Awake()) return;
        var given = give.Where(i => GodotObject.IsInstanceValid(i) && n.Pack.Contains(i)).Take(3).ToList();
        if (given.Count == 0) return;
        for (int i = 0; i < given.Count; i++)
        {
            n.Pack.Remove(given[i]); n.PackChanged();
            if (n.Carried == given[i].Data.TempName) n.Carried = null;
            _box[i] = given[i];
        }
        var r = Match(given);
        if (r == null)
        {
            for (int i = 0; i < 3; i++) if (_box[i] is { } b) { n.TakeIntoPack(b); _box[i] = null; }
            SayNear(_ariel, "Ariel turns the things over and hands them back. \"These will not marry, friend.\"", 4, 5);
            if (NpcLog) GD.Print($"[030npc] nothing to make from {string.Join(", ", given.Select(g => g.Data.TempName))}");
            return;
        }
        _npcClient = n; _making = r; _work = WorkLen; _workSfx = 0;
        SayNear(_ariel, $"{n.DisplayName} sets something down on Ariel's desk. Its little hands begin to fly.", 4, 5);
        if (NpcLog) GD.Print($"[030npc] {n.Name} hands over {string.Join(", ", given.Select(g => g.Data.TempName))}: making {string.Join(", ", r.Out.Select(o => o.temp))}");
    }

    /// <summary>The NPC's order is done: the ingredients spent, what was made into its pack (or on the desk, if it
    /// has gone), anything unused back to it.</summary>
    void NpcFinish()
    {
        var n = _npcClient; _npcClient = null;
        var r = _making; _making = null;
        bool here = n != null && GodotObject.IsInstanceValid(n) && !n.IsDead && n.GlobalPosition.DistanceTo(_ariel.GlobalPosition) < 4;
        if (r == null) return;
        var used = new System.Collections.Generic.List<ItemNode>();
        foreach (var need in r.In)
        {
            int i = System.Array.FindIndex(_box, b => b != null && !used.Contains(b) && need(b));
            if (i >= 0) used.Add(_box[i]!);
        }
        var had = used.SelectMany(u => ScpcbD.Player.Inventory.Contents(u.Data)).ToList(); ItemNode? holds = null;   // (a vest's pockets)
        foreach (var u in used) { for (int i = 0; i < 3; i++) if (_box[i] == u) _box[i] = null; Inv.WorldItems.Remove(u); u.QueueFree(); }
        var made = new System.Collections.Generic.List<string>();
        foreach (var (name, temp) in r.Out)
        {
            var it = Item(name, temp, _ariel.Position + new Vector3(0, 0.5f, -0.4f));
            if (it.Data.InvSlots > 0) holds = it;
            if (here) n!.TakeIntoPack(it);
            made.Add(temp);
        }
        var spill = ScpcbD.Core.Units.BlitzToMeters; var sp = (_ariel.GlobalPosition + Vector3.Up * 0.6f) / spill;
        if (had.Count > 0) ScpcbD.Player.Inventory.MergeContents(holds?.Data ?? new ScpcbD.Sim.Items.ItemInstance(), had, Inv.WorldItems, new Vector3(sp.X, sp.Y, -sp.Z));
        for (int i = 0; i < 3; i++)
            if (_box[i] is { } b)
            {
                _box[i] = null;
                if (here) n!.TakeIntoPack(b);
                else { b.Data.Picked = false; b.GlobalPosition = _ariel.GlobalPosition + new Vector3(0, 0.3f, 0); b.Visible = true; b.Wake(); }
            }
        if (here) SayNear(_ariel, $"Ariel hands {n!.DisplayName} what it made. \"Use it well.\"", 4, 5);
        if (NpcLog) GD.Print($"[030npc] made {string.Join(", ", made)} for {(n == null ? "-" : n.Name)}{(here ? "" : " (left on the desk)")}");
    }

    sealed class Recipe
    {
        public System.Func<ItemNode, bool>[] In = null!;
        public (string name, string temp)[] Out = null!;
        public string Done = "";
        public string? Start;
        public bool Forbidden;
    }

    static System.Func<ItemNode, bool> T(params string[] temps) => n => temps.Contains(n.Data.TempName);
    static System.Func<ItemNode, bool> N(string name) => n => n.Data.Name == name;
    static Recipe R(System.Func<ItemNode, bool>[] i, string done, params (string, string)[] o) => new() { In = i, Out = o, Done = done };

    /// <summary>The combination table: every recipe whose ingredients are all in the boxes (each box used once);
    /// the one using the most boxes wins, so three-part recipes beat the two- and one-part ones inside them.</summary>
    static readonly Recipe[] Table = BuildTable();

    static Recipe[] BuildTable()
    {
        var bat = T("bat"); var anyBat = T("bat", "18vbat");
        var cardsUp = new (string from, string to, string name)[] { ("key1", "key2", "Level 2 Key Card"), ("key2", "key3", "Level 3 Key Card"), ("key3", "key4", "Level 4 Key Card"), ("key4", "key5", "Level 5 Key Card") };
        var list = new System.Collections.Generic.List<Recipe>
        {
            // Ariel's own work
            R(new[] { T("wire030"), bat, T("crystal030") }, "Wire, cell, crystal; a twist, a spark. A lamp that glows a faint violet. \"The invisible light. It will keep the shadows honest.\"", ("UV Lamp", "uvlamp030")),
            R(new[] { T("cup", "emptycup") }, "Ariel steeps it with something from its sleeve and pours off a little amber bottle. \"For the aching head, and for burns beneath the skin.\"", ("Ariel's Tincture", "tincture030")),
            R(new[] { T("firstaid", "finefirstaid", "firstaid2") }, "Ariel unpicks the box and boils down what is in it. \"For the aching head, and for burns beneath the skin. Sip, do not gulp.\"", ("Ariel's Tincture", "tincture030"), ("Small First Aid Kit", "finefirstaid")),
            // keys: two of a rank make the next; two fives and a metal ingot make the one that opens everything
            R(new[] { T("key5"), T("key5"), T("scp148ingot") }, "Ariel melts the ingot into the cards' strips and presses them together. The card that comes out is black. \"It will open any door. Do not tell them I made it.\"", ("Key Card Omni", "key6")),
            // two wallets sewn into one that folds in three: a third row of pockets (user 2026-12-14)
            R(new[] { N("Clipboard"), N("Clipboard") }, "Ariel lays the two boards together, binds them at the spine with copper wire and cuts tabs for every page. \"Now thy papers have a home, each in its place.\"", (ScpcbD.Player.StorageClip.Name, ScpcbD.Player.StorageClip.Temp)),
            R(new[] { N("Wallet"), N("Wallet") }, "Ariel unpicks the two wallets and sews them back as one, folding in three. \"More pockets for thy little cards.\"", ("Trifold Wallet", "wallet")),
            R(new[] { T("key0", "misc"), T("key1") }, "Ariel shaves the strip and re-lays it. \"Thy masters' locks are very simple.\"", ("Level 2 Key Card", "key2")),
            // power: cells and the machines they run
            R(new[] { bat, bat }, "Ariel wires the two cells in series and wraps them in waxed paper. \"Twice the lightning.\"", ("18V Battery", "18vbat")),
            R(new[] { T("radio"), T("18vbat") }, "Ariel opens the back of the radio and fits the larger cell. \"Now it will speak further.\"", ("Radio Transceiver", "18vradio")),
            R(new[] { T("radio"), T("radio") }, "Ariel takes both radios apart and builds one from the best of them, its cell sealed in for good. \"It will never tire. Thy masters keep such things for themselves.\"", ("O5 Radio", "fineradio")),
            R(new[] { T("radio"), N("Electronical components") }, "Ariel rebuilds the radio's heart. It hums on frequencies you didn't know it had.", ("Radio Transceiver", "veryfineradio")),
            R(new[] { T("radio"), bat }, "Ariel trims the radio's coils. \"It hears better now.\"", ("Radio Transceiver", "fineradio")),
            R(new[] { T("nav"), N("Electronical components") }, "Ariel rebuilds the navigator. Its screen now shows rooms nobody has walked into.", ("S-NAV Navigator Ultimate", "nav")),
            R(new[] { T("nav"), anyBat }, "Ariel fits the cell and teaches the navigator to listen for the doors' signals.", ("S-NAV 310 Navigator", "nav")),
            R(new[] { T("nvgoggles"), T("crystal030") }, "Ariel sets the violet crystal behind the lenses. The goggles see by a light you can't.", ("Night Vision Goggles", "supernv")),
            R(new[] { T("nvgoggles"), anyBat }, "Ariel gives the goggles a better cell and a cleaner eyepiece.", ("Night Vision Goggles", "finenvgoggles")),
            R(new[] { N("Electronical components"), T("wire030"), bat }, "Ariel solders the parts into a box with a little speaker. \"A talking box. They are everywhere here.\"", ("Radio Transceiver", "radio")),
            R(new[] { N("Electronical components"), bat }, "Ariel solders the parts onto a little screen. \"A map that draws itself.\"", ("S-NAV 300 Navigator", "nav")),
            R(new[] { T("fuel115"), T("fuel115") }, "Ariel boils the two cans down over a blue flame until one is left, clear as water. \"Thy little engine will drink of this but once.\"", ("Premium Diesel", "premium115")),
            // metal: plates stiffen armour and masks
            R(new[] { T("scp148"), T("scp148") }, "Ariel beats the two plates into one heavy ingot. It hums faintly.", ("SCP-148 Ingot", "scp148ingot")),
            R(new[] { T("vest"), T("scp148"), T("scp148") }, "Ariel sews both plates into the vest. It's enormously heavy.", ("Bulky Ballistic Vest", "veryfinevest")),
            R(new[] { T("vest"), T("scp148") }, "Ariel sews the plate into the vest's front.", ("Heavy Ballistic Vest", "finevest")),
            R(new[] { T("gasmask"), T("scp148") }, "Ariel lines the mask with the metal and re-seals the filter.", ("Heavy Gas Mask", "gasmask3")),
            R(new[] { T("gasmask"), T("crystal030") }, "Ariel grinds the crystal into the filter. \"Breathe; it will keep out more than air.\"", ("Gas Mask", "supergasmask")),
            R(new[] { T("hazmatsuit", "hazmatsuit2"), T("scp148") }, "Ariel stitches the plate into the suit's chest.", ("Heavy Hazmat Suit", "hazmatsuit3")),
            // medicine
            R(new[] { T("pill"), T("pill"), T("pill") }, "Ariel crushes the three, mixes, and rolls one red pill. \"This one is true.\"", ("SCP-500-01", "scp500")),
            R(new[] { T("scp500") }, "Ariel cuts the red pill with great care into three. \"Each a little of the cure.\"", ("Pill", "pill"), ("Pill", "pill"), ("Pill", "pill")),
            R(new[] { T("syringe"), T("scp500") }, "Ariel dissolves the pill and draws it up. The syringe glows faintly red.", ("Syringe", "veryfinesyringe")),
            R(new[] { T("syringe"), T("firstaid", "finefirstaid", "firstaid2", "tincture030") }, "Ariel draws a clear dose into the syringe. \"For haste, and for pain.\"", ("Syringe", "finesyringe")),
            R(new[] { T("eyedrops", "fineeyedrops"), T("cup", "tincture030") }, "Ariel adds its tincture to the drops. \"Thine eyes will thank thee.\"", ("Eyedrops", "supereyedrops")),
            // odds and ends
            R(new[] { T("cigarette"), T("420") }, "Ariel rolls the herb into the paper, sniffing it doubtfully. \"An apothecary's weed.\"", ("Joint", "420s")),
            R(new[] { T("coin"), T("coin") }, "Ariel melts the two coins and strikes one heavier. \"Coin of thy realm, I think.\"", ("Quarter", "25ct")),
            R(new[] { T("paper", "oldpaper") }, "Ariel folds the paper with quick, exact creases into a little bird.", ("Origami", "misc")),
            R(new[] { T("hand", "hand2"), T("key1", "key2", "key3", "key4", "key5") }, "Ariel presses the dead hand's print into the card's strip. You'd rather not watch.", ("Black Severed Hand", "hand2")),
        };
        foreach (var (from, to, name) in cardsUp)
            list.Add(R(new[] { T(from), T(from) }, $"Ariel lays the two cards together and works the strips with a needle. \"One {name.Replace(" Key Card", "")}.\"", (name, to)));
        // forbidden: the white metal that burns like the sun (the article's magnesium) - security comes
        var mg = R(new[] { T("scp148ingot", "scp148"), anyBat, T("crystal030") }, "Ariel hands you a curl of bright grey metal. \"There. Now hide it, friend - they are coming.\"", ("Magnesium Ribbon", "misc"));
        mg.Forbidden = true;
        list.Add(mg);
        return list.ToArray();
    }

    Recipe? Match(System.Collections.Generic.List<ItemNode> given)
    {
        Recipe? best = null;
        foreach (var r in Table)
        {
            var left = new System.Collections.Generic.List<ItemNode>(given);
            bool ok = true;
            foreach (var need in r.In)
            {
                var hit = left.FirstOrDefault(n => need(n));
                if (hit == null) { ok = false; break; }
                left.Remove(hit);
            }
            if (ok && (best == null || r.In.Length > best.In.Length)) best = r;
        }
        return best;
    }

    void Forbidden(bool make = true)
    {
        if (make)
        {
            Give("Magnesium Ribbon", "misc");
            Say("Ariel works for a long minute and hands you a curl of bright grey metal. \"There. Now hide it, friend - they are coming.\"", 6);
        }
        GD.Print("[030] forbidden synthesis: security check");
        // the room's sensors flag it: two guards come to check the cell, shooting
        var g1 = Human(NpcHuman.Kind.Guard, new Vector3(-0.5f, 0, 0.8f), 0, "Security");
        var g2 = Human(NpcHuman.Kind.Guard, new Vector3(0.5f, 0, 0.8f), 0, "Security");
        foreach (var g in new[] { g1, g2 }) { g.PostIn(this, RootYawDeg + 180); g.AttackPlayer(); }   // into the cell after whoever ordered it
        Say("Intercom: \"Unauthorised synthesis in SCP-030's cell. Security to the cell - armed response.\"", 6);
    }

    void Give(string name, string temp)
    {
        var it = Item(name, temp, L(Player.GlobalPosition) + Vector3.Up * 0.5f);
        Inv.PickItem(it);
    }

    public override string Describe() => $"dimmer {_dimmer} carried {_carried} awake {Awake()} uv {HasUv()}";

    public override void Test(string arg)
    {
        if (arg == "synth") { Player.Teleport(W(new Vector3(0, 0.5f, Depth - 2.5f)), Mathf.DegToRad(RootYawDeg)); Forbidden(false); return; }   // security comes in (--chamberwatch=none)
        if (arg is "npcsci" or "npcd" or "npcdark")
        {
            if (arg == "npcdark") { _dimmer = 0; ApplyDimmer(); arg = "npcsci"; }
            else if (_dimmer == 0) { _dimmer = 2; ApplyDimmer(); }
            // an NPC beside Ariel's door with things for it (two Level 2 cards; a Class-D: a battery, a coin, a card)
            var h = Human(arg == "npcsci" ? NpcHuman.Kind.Clerk : NpcHuman.Kind.ClassD, new Vector3(0.6f, 0, 2.2f), 180, arg == "npcsci" ? "Dr. Test" : "D-0030");
            h.Role = arg == "npcsci" ? HumanRole.Scientist : HumanRole.ClassD;
            foreach (var (nm, tn) in arg == "npcsci" ? new[] { ("Level 2 Key Card", "key2"), ("Level 2 Key Card", "key2") } : new[] { ("9V Battery", "bat"), ("Gas Mask", "gasmask"), ("Level 1 Key Card", "key1") })
                h.TakeIntoPack(Item(nm, tn, new Vector3(0, 0.5f, 2)));
            var job = PlanAriel(h);
            if (job != null) h.StartStationJob(job);
            GD.Print($"030 npc test: {h.Name} {(job != null ? "starts" : "has NO job")} pack {string.Join(",", h.Pack.Select(i => i.Data.TempName))}");
            var tree = (SceneTree)Engine.GetMainLoop();
            for (int i = 1; i <= 16; i++) tree.CreateTimer(i * 1.0).Timeout += () => GD.Print($"030 npc test: {h.StationState} goal {h.GoalName} work {_work:0} pack {string.Join(",", h.Pack.Where(GodotObject.IsInstanceValid).Select(x => x.Data.TempName))} at {L(h.GlobalPosition):0.0}");
            return;
        }
        switch (arg)
        {
            case "dark": _dimmer = 0; ApplyDimmer(); break;
            case "parts":
                Give("Copper Wire", "wire030"); Give("Violet Crystal", "crystal030"); Give("9V Battery", "bat");
                break;
            case "uv": Give("UV Lamp", "uvlamp030"); break;
            case "carry": PickUp(); break;
            case "craft":
                _dimmer = 2; ApplyDimmer();
                _box[0] = Item("Copper Wire", "wire030", DeskAt); _box[1] = Item("Violet Crystal", "crystal030", DeskAt); _box[2] = Item("9V Battery", "bat", DeskAt);
                foreach (var b in _box) { b!.Data.Picked = true; b.Visible = false; }
                ExchangeClosed(); break;
            case "diesel":
                _dimmer = 2; ApplyDimmer();
                _box[0] = Item("Diesel Can", "fuel115", DeskAt); _box[1] = Item("Diesel Can", "fuel115", DeskAt);
                foreach (var b in _box.Where(b => b != null)) { b!.Data.Picked = true; b.Visible = false; }
                ExchangeClosed();
                Root.GetTree().CreateTimer(20).Timeout += () => GD.Print($"[cross] 030 diesel: made [{string.Join("; ", Inv.Slots.Concat(_box).Where(n => n != null).Select(n => n!.Data.Name).Distinct())}]");
                break;
            case "keys":
                _dimmer = 2; ApplyDimmer();
                _box[0] = Item("Level 2 Key Card", "key2", DeskAt); _box[1] = Item("Level 2 Key Card", "key2", DeskAt);
                foreach (var b in _box.Where(b => b != null)) { b!.Data.Picked = true; b.Visible = false; }
                ExchangeClosed(); break;
            case "wallets":
                // two wallets, a keycard in each: one Trifold Wallet holding both cards
                _dimmer = 2; ApplyDimmer();
                _box[0] = Item("Wallet", "wallet", DeskAt); _box[1] = Item("Wallet", "wallet", DeskAt);
                foreach (var (w, k) in new[] { (_box[0]!, "key2"), (_box[1]!, "key3") })
                {
                    var c = Item(k == "key2" ? "Level 2 Key Card" : "Level 3 Key Card", k, DeskAt); c.Data.Picked = true; c.Visible = false;
                    w.Data.SecondInv[0] = c.Data;
                }
                foreach (var b in _box.Where(b => b != null)) { b!.Data.Picked = true; b.Visible = false; }
                ExchangeClosed();
                Root.GetTree().CreateTimer(30).Timeout += () =>
                {
                    var t = Inv.Slots.Concat(_box).FirstOrDefault(n => n?.Data.Name == "Trifold Wallet");
                    GD.Print(t == null ? "[030] wallets: no trifold" : $"[030] wallets: Trifold Wallet {t.Data.InvSlots} pockets holding [{string.Join("; ", ScpcbD.Player.Inventory.Contents(t.Data).Select(c => c.Name))}]");
                };
                break;
            case "trade": _dimmer = 2; ApplyDimmer(); Give("9V Battery", "bat"); Give("9V Battery", "bat"); OpenExchange(); break;
            case "drop": PickUp(); if (_held != null) Inv.DropItem(_held); break;
            case "dropfar":
                // carried out of the room into the corridor, set down there, then looked at (the 2026-12-14 report)
                PickUp();
                Player.Teleport(W(new Vector3(0, 1.4f, -6f)), Mathf.DegToRad(RootYawDeg + 180));
                Root.GetTree().CreateTimer(1.5).Timeout += () => { if (_held != null) Inv.DropItem(_held); };
                Root.GetTree().CreateTimer(2.5).Timeout += () => { Player.PitchDeg = 40; };
                Root.GetTree().CreateTimer(3.5).Timeout += () => GD.Print($"[030] dropfar: ariel at {L(_ariel.GlobalPosition):0.0} inside {PlayerInside} near {Near}");
                break;
        }
    }

    const string DocText = @"Item #: SCP-030

Object Class: Safe

Special Containment Procedures: SCP-030 is kept in a modified humanoid containment cell fitted with a dimmer switch (to 2000 lumens) and blackout curtains. Staff can kill the lights from outside the cell; SCP-030 is inert in total darkness. SCP-030 carries a tracking device and is not to leave its site.

Requests for SCP-030's consultation are formal and are recorded. SCP-030 is denied all modern scientific journals. Fiction is limited to works from 1623 or earlier.

Description: SCP-030 is a homunculus, reportedly created in 1603, approximately the size of a small child. It is intelligent, courteous, and highly skilled in natural philosophy. It has produced a number of devices and preparations for Foundation staff on request.

Note: synthesis of restricted materials will trigger a security response.";

    const string Request = @"CONSULTATION REQUEST 030-17

Requested by: Dr. ████, Containment Engineering
Request: a portable light source safe to use near SCP-017.

Result: SCP-030 produced a ""lamp of the invisible light"" from copper wire, a 9V cell and a violet crystal from its own shelf (it refused to say where it got the crystal). The lamp emits strongly in the ultraviolet. SCP-017 declined to approach it in testing.

Comment from SCP-030: ""Thou might'st have only asked, sir. The crystal was mine.""";
}
