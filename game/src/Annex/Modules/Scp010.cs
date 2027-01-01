using System.Linq;
using System.Collections.Generic;
using Godot;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-010 "Collars of Control" (Le Blue Dude). LCZ test chamber and observation booth; a locker
/// of six numbered collar boxes (some open); a collared D-class frozen mid-test; a dead
/// researcher with the remote (SCP-010-1). Tune the remote to the right collar (2-7) to take
/// control: Follow / Go there / Hold (stare) / Attack (armed wearers). The remote drains its
/// battery; a dead battery or a dropped remote makes the puppet panic and run. Sneaking: crouch to
/// lower noise and guards' detection range; sneak up behind an unaware guard and click with a
/// spare collar to take control of them. If they see you, they shoot. (A guard post in this
/// module is the test.) Omega-7's SCPs answer the remote too (user 2026-12-20): within 10 m of SCP-076-2 or SCP-105,
/// their channel shows; tuned to, they're yours (Able attacks with his blades, Iris photographs) until you're 25 m away.
/// </summary>
public sealed partial class Scp010 : AnnexModule
{
    public override int EntranceKey => 2; // no level in the article: Safe, Level 2
    public override string Number => "010";
    public override string ObjectClass => "Safe";
    public override string Title => "Collars of Control";
    public override float Width => 18f;
    public override float Depth => 18f;

    const float H = 3.6f, Booth = 5f;

    sealed class Puppet
    {
        public NpcHuman Npc = null!;
        public int Collar;
        public enum Cmd { Idle, Follow, Goto, Hold, Panic, Attack, Hunt }
        public NpcHuman? Victim;
        public float ShotTimer;
        public int Shots;
        public Cmd Mode = Cmd.Idle;
        public Vector3 Target;      // world
        public float HoldYaw, PanicTimer;
        public string Name = "";
        public bool Linked;
        /// <summary>"076" (Able's control collar) or "105" (Iris's tracking implant): an Omega-7 SCP the remote can
        /// pick up when you're near them with it (user 2026-12-20). Empty for SCP-010's own collars.</summary>
        public string Scp = "";
        public bool Controlled;
        public float FarT;          // ticks spent far behind while following (catch-up)
        public Node3D? Prey;        // Able's hunt: who he's going for
        public float PreyT;   // an SCP: tuned to at least once and still in range (its own AI is off)
        public Color Color = Colors.White;
        public Label3D? Tag;
        public Node3D? Marker;
        public List<ItemNode> Items => Npc.Pack; // the NPC's own pack, so it can be searched once dead
    }

    readonly List<Puppet> _wearers = new();
    ScpcbD.World.Npcs.Npc173? _test173;   // everyone wearing a collar
    Puppet? _tuned;                          // the one the remote controls
    int _remoteCollar = 2;
    NpcHuman _guard = null!;
    bool _guardAlert;
    int _collarsLeft = 2;
    /// <summary>Able and Iris: the remote picks up their channel within ScpPickup metres of you, and holds them while
    /// they stay within ScpRange; past that, or with the remote dead or gone, they're let go (back to Omega-7).</summary>
    const float ScpPickup = 10f, ScpRange = 25f;
    /// <summary>Able's hunt order: hostiles within this of the player (user 2026-12-20).</summary>
    const float HuntRange = 15f;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-3.8f, 0, 13.5f), new Vector3(-4f, 1.55f, 12f));

    public override void Build()
    {
        var floor = AnnexKit.Mat("tilefloor.jpg");
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(floor, wall, AnnexKit.Mat("ceiling.jpg"), H);
        float hw = Width / 2;
        // booth/chamber wall with a window and a doorway
        Partition(new Vector3(-hw, 0, Booth), new Vector3(3, 0, Booth), H, wall,
            new AnnexKit.Hole(1f, 6f, 1.0f, 2.4f, true),
            new AnnexKit.Hole(8.6f, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(-hw + 8.6f + Annex.DoorHoleW / 2, 0, Booth), 0);
        // guard post: x 3..9 along the whole depth, doorway from the booth
        Partition(new Vector3(3, 0, 0), new Vector3(3, 0, Depth), H, wall, new AnnexKit.Hole(1.2f, 2.4f, 0, 2.9f));
        Kit.Light(new Vector3(-3, H - 0.15f, 2.5f), new Color(1f, 0.97f, 0.9f), 0.9f, 9);
        Kit.Light(new Vector3(-3, H - 0.15f, 11.5f), new Color(1f, 0.97f, 0.9f), 1.0f, 11);
        Kit.Light(new Vector3(6, H - 0.15f, 9), new Color(1f, 0.93f, 0.8f), 0.8f, 10);
        Kit.Plate("TEST CHAMBER\nSCP-010", new Vector3(-5, 2.9f, Booth - 0.134f), 180, 0.9f, AnnexPlates.Style.Black);
        Kit.Plate("SECURITY\nPOST 4", new Vector3(2.98f, 2.95f, 1.0f), -90, 0.5f, AnnexPlates.Style.Black);

        // booth: console, the dead researcher, the remote, the collar locker
        Model("console", new Vector3(-6.2f, 0, Booth - 0.5f), 0, true);
        Model("console", new Vector3(-3.8f, 0, Booth - 0.5f), 0, true);
        var doc = Corpse(NpcHuman.Kind.ClassD, new Vector3(-1.5f, 0, 2.6f), 120, "Dr. Oyelaran");
        doc.ChangeTexture(2); doc.SetFrame(0); doc.SetFrame(19);
        Item("SCP-010-1 Remote", "scp010remote", new Vector3(-1.2f, 0.06f, 1.6f)).Data.State = 100; // just past the researcher's outstretched hand, in plain view
        var locker = Model("locker010", new Vector3(-8.6f, 0, 2.5f), -90, true);
        // the spare collars sit in the open boxes; each one is picked up by looking at it
        foreach (var name in new[] { "Collar3", "Collar6" })
            if (locker.FindChild(name, true, false) is Node3D cn)
            {
                Annex.Clickable? ck = null;
                ck = Click(cn, 2.2f, () => { TakeCollar(cn); if (ck != null) ck.Removed = true; });
                _boxes.Add((cn, ck));
            }
        Kit.Plate("SCP-010\nCOLLARS", new Vector3(-8.98f, 2.25f, 2.5f), 90, 0.5f, AnnexPlates.Style.Black);
        Kit.LabelPlate("010", new Vector3(-7.6f, 1.75f, Booth - 0.134f), 180);
        int subjectCollar = Rand(2, 7);
        Doc("SCP-010 Test Log", TestLog(subjectCollar), new Vector3(-6.4f, 0.84f, Booth - 0.92f));
        Doc("Document SCP-010", DocText, new Vector3(-4.0f, 0.84f, Booth - 0.92f));

        // the collared D-class, frozen mid-test
        var d = Human(NpcHuman.Kind.ClassD, new Vector3(-4, 0, 12), 180, "Collared D-class");
        _wearers.Add(new Puppet { Npc = d, Collar = subjectCollar, Mode = Puppet.Cmd.Hold, HoldYaw = d.Yaw, Name = "D-4471" });
        _subject = d;
        FitCollar(d);

        var prevWatch = ScpcbD.World.Npcs.Npc173.WatchedByOthers; ScpcbD.World.Npcs.Npc173.WatchedByOthers = s => prevWatch?.Invoke(s) == true || PuppetsWatch(s);
        // chained: replacing the hook dropped every module's built before this one (user 2026-12-19: "the ptfe box and key
        // do not combine anymore" - SCP-068's key, once 010 came after it in the map)
        var prevCombine = ScpcbD.Player.Inventory.ExtraCombine;
        ScpcbD.Player.Inventory.ExtraCombine = (inv, sel, target) =>
        {
            if (target.Data.TempName != "scp010remote" || sel.Data.TempName is not ("bat" or "battery" or "18vbat")) return prevCombine?.Invoke(inv, sel, target) == true;
            inv.RemoveItem(sel);
            target.Data.State = 100;
            Say("You swap the battery into the remote. The screen lights up.", 5);
            return true;
        };

        // the guard, facing away from the booth door
        _guard = Human(NpcHuman.Kind.Guard, new Vector3(6, 0, 13), 0, "Guard");
        _guard.Yaw = RootYawDeg + 180; // looks toward local +z (away from the doorway at z ~2.4)
        _guard.State = 99;
        Model("desk", new Vector3(7.4f, 0, 14.6f), 0, true); // drawers toward the guard
        Item("9V Battery", "bat", new Vector3(7.4f, 0.82f, 14.5f));
    }

    static string TestLog(int collar) =>
        "SCP-010 — Test 010-14\n\n" +
        $"Subject: D-4471. Collar: #{collar}. Remote: SCP-010-1, tuned to #{collar}.\n\n" +
        "13:02 Collar fitted. Subject resisted, then calmed.\n" +
        "13:05 'Walk to the far wall.' Subject complied. Reports 'my legs are doing it.'\n" +
        "13:09 'Hold.' Subject froze in place, eyes open.\n" +
        "13:11 ALARM. Lockdown. Dr. Oyelaran went to the door with the remote.\n" +
        "13:12 [no further entries]\n";

    const string DocText =
        "Item #: SCP-010\nObject Class: Safe\n\n" +
        "Special Containment Procedures: the collars are stored in numbered boxes in the test chamber's locker; " +
        "SCP-010-1 (the remote) is kept separately. Collars are only to be fitted to Class-D personnel.\n\n" +
        "Description: SCP-010 is a set of collars controlled by SCP-010-1. Once a collar is fitted it cannot be " +
        "removed without its key, and the wearer's body follows commands given through the remote, though " +
        "their mind stays their own. The remote runs on standard batteries. **If the signal is lost, wearers " +
        "regain control of their bodies, usually in a state of panic.**\n\n" +
        "— original article by Le Blue Dude (CC BY-SA 3.0)";

    static void FitCollar(NpcHuman n)
    {
        n.WearsScp = true;
        var c = new Node3D { Name = "Collar", Position = new Vector3(0, n.Type == NpcHuman.Kind.Guard ? 1.12f : 1.08f, -0.01f) };
        AnnexModels.Collar010(c, true);
        // the guard's armoured neck is wider than a bare one: a bigger band, so it shows over the armour
        if (n.Type == NpcHuman.Kind.Guard) c.Scale = new Vector3(1.45f, 1.2f, 1.45f);
        n.AddChild(c);
        if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--collardebug") >= 0) c.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.05f, Height = 0.1f }, MaterialOverride = AnnexMesh.Solid(new Color(0, 1, 0), 0.5f, 0, 5), Position = new Vector3(0.25f, 0, 0) });
    }

    void TakeCollar(Node3D shown)
    {
        if (_collarsLeft <= 0) return;
        _collarsLeft--;
        shown.Visible = false;
        var it = Item("SCP-010 Collar", "scp010collar", L(shown.GlobalPosition));
        Inv.PickItem(it);
        Say(_collarsLeft > 0 ? "You take a spare collar from its box." : "You take the last spare collar.", 4);
    }

    // ---------------------------------------------------------------- the remote
    //
    // Double-click SCP-010-1 to hold it. While it's in your hand:
    //   double-click                  -> the tuned subject walks where you're aiming and stands (a marker in its colour)
    //   click                         -> its orders: follow, stay and stare, give/take/drop items, rename, attack
    //   click another subject         -> tune to its collar, and its orders
    // (user 2026-12-22: "double click with the remote the move command and a single click to be the menu")
    //   right-click                   -> put the remote away
    // Every subject you've had a signal from gets its own colour: a blink meter and status on the left
    // (above yours), and its name above its head.

    static readonly Color[] Palette =
    {
        new(0.35f, 0.85f, 1f), new(1f, 0.45f, 0.85f), new(0.55f, 1f, 0.35f),
        new(1f, 0.65f, 0.2f), new(0.7f, 0.55f, 1f), new(1f, 0.92f, 0.3f),
    };

    /// <summary>The channel, short (HUD tags) and long (messages).</summary>
    static string Ch(Puppet w) => w.Scp == "" ? $"#{w.Collar}" : w.Scp;
    static string Chan(Puppet w) => w.Scp == "" ? $"Collar #{w.Collar}" : w.Scp == "076" ? "SCP-076-2's collar" : "SCP-105's implant";

    ItemNode? Remote()
    {
        foreach (var s in Inv.Slots) if (s?.Data.TempName == "scp010remote") return s;
        return null;
    }

    bool Held => Inv.SelectedItem?.Data.TempName == "scp010remote" && !Inv.InvOpen;

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName == "scp010collar") return TryCollar();
        if (item.Data.TempName != "scp010remote") return false;
        if (item.Data.State <= 0) { Inv.SelectedItem = null; Say("The remote's screen is dead. It needs a battery (drag one onto it)."); return true; }
        Inv.SelectedItem = item; // in hand
        Say(_tuned == null ? "SCP-010-1 in hand. Click to pick a collar." : $"SCP-010-1 in hand: click for {_tuned.Name}'s orders, double-click to send them where you're aiming.", 6);
        return true;
    }

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != "scp010remote") return false;
        if (held.Data.State <= 0) { Say("The remote's screen is dead."); return true; }
        Sfx.Play2D(Player, "SFX\\Interact\\Button.ogg");
        var (point, who) = Aim();
        // the second click of a double-click: go there (beside someone, if that's who is aimed at)
        if (_clicks.Remove(Player) && _tuned != null)
        {
            if ((point ?? (who != null && who != _tuned.Npc ? who.GlobalPosition : null)) is { } p)
            {
                _tuned.Mode = Puppet.Cmd.Goto;
                _tuned.Target = p;
                PlaceMarker(_tuned, p);
                Say($"{_tuned.Name}: moving.", 2);
            }
            return true;
        }
        var w = who == null ? null : _wearers.Find(x => x.Npc == who);
        // the menu, once it's clear no second click is coming (nobody to send anywhere: at once)
        if (_tuned == null) Menu(w); else _clicks[Player] = (DoubleClickTicks, w);
        return true;
    }

    /// <summary>A click waiting to see whether it's half of a double-click, per player: ticks left, the subject aimed at.</summary>
    readonly Dictionary<ScpcbD.Player.PlayerController, (float left, Puppet? at)> _clicks = new();
    const float DoubleClickTicks = 21;   // 0.3 s

    public override void PlayerTick(float ft)
    {
        if (_clicks.Count == 0 || !_clicks.TryGetValue(Player, out var c)) return;
        if (!Held || Player.KillTimer < 0) { _clicks.Remove(Player); return; }   // put away meanwhile
        if ((c.left -= ft) > 0) { _clicks[Player] = c; return; }
        _clicks.Remove(Player);
        Menu(c.at);
    }

    void Menu(Puppet? at)
    {
        if (at != null && at != _tuned && _wearers.Contains(at)) { _remoteCollar = at.Collar; Retune(); }
        if (_tuned == null) TuneMenu(); else Orders(_tuned);
    }

    void TuneMenu()
    {
        var opts = new List<string>();
        var chans = new List<int>();
        for (int c = 2; c <= 7; c++)
        {
            var w = _wearers.Find(x => x.Collar == c && x.Linked);
            opts.Add($"Collar #{c}" + (w != null ? $"  ({w.Name})" : ""));
            chans.Add(c);
        }
        foreach (var w in _wearers.Where(x => x.Scp != ""))
        {
            opts.Add($"{(w.Scp == "076" ? "Omega-7 collar (SCP-076-2)" : "Tracking implant (SCP-105)")}" + (w.Controlled ? $"  ({w.Name})" : "  - in range"));
            chans.Add(w.Collar);
        }
        A.Ui.ShowDialog("", "SCP-010-1 — select a collar channel.", opts.ToArray(), pick =>
        {
            if (pick < 0 || pick >= chans.Count) return;
            _remoteCollar = chans[pick];
            Retune();
            if (_tuned == null) Say($"Collar #{_remoteCollar}: no response.", 3);
        });
    }

    void Orders(Puppet w)
    {
        var opts = new List<(string text, System.Action act)>
        {
            ("Follow me", () => { w.Mode = Puppet.Cmd.Follow; ClearMarker(w); }),
            ("Stay here and stare where I'm looking", () => { w.Mode = Puppet.Cmd.Hold; w.HoldYaw = Player.YawDeg; ClearMarker(w); Say($"{w.Name} turns and stares, unblinking."); }),
            ("Give them an item...", () => GiveMenu(w)),
        };
        if (w.Items.Count > 0)
        {
            opts.Add(("Take an item from them...", () => TakeMenu(w)));
            opts.Add(("Drop everything they carry", () => DropAll(w)));
        }
        opts.Add(("Rename...", () => A.Ui.Prompt($"Name for {Chan(w)}:", w.Name, n => { if (n.Trim() != "") Rename(w, n.Trim()); })));
        if (w.Scp == "076")
            opts.Add(($"Attack every hostile within {HuntRange:0} m of me", () =>
            {
                w.Mode = Puppet.Cmd.Hunt; w.Prey = null; w.PreyT = 0; ClearMarker(w);
                Say($"{w.Name}'s blades come out. He keeps close to you, and goes for anything that turns on you.", 5);
            }));
        if (w.Scp == "105")
            opts.Add(("Photograph where I'm looking", () =>
            {
                if (AnnexIris105.Busy) { Say($"{w.Name} is already taking one."); return; }
                if (AnnexIris105.Photos.Count >= AnnexIris105.MaxPhotos) { Say($"{w.Name} has no film left."); return; }
                var at = AimPoint();
                w.Mode = Puppet.Cmd.Hold; ClearMarker(w);
                AnnexIris105.ShootNow(A, at + Vector3.Up * 0.4f);
                w.HoldYaw = w.Npc.Yaw;
                Say($"{w.Name} lifts the camera. The flash goes off.", 3);
            }));
        if (w.Scp != "")
            opts.Add(("Let go of them", () => DropScp(w, $"You release {Chan(w)}. {w.Name} shakes it off and goes back to Omega-7.")));
        if (w.Npc.Type == NpcHuman.Kind.Guard && w.Scp == "")
            opts.Add(("Attack who I'm looking at", () =>
            {
                var target = LookedAtHuman(w.Npc);
                if (target == null) { Say("Look at a target first."); return; }
                w.Mode = Puppet.Cmd.Attack; w.Victim = target; w.ShotTimer = 20;
                Say($"{w.Name} turns on {target.Described}.");
            }));
        opts.Add(("Tune to another collar", TuneMenu));
        string carrying = w.Items.Count == 0 ? "nothing" : string.Join(", ", w.Items.ConvertAll(i => i.Data.Name));
        A.Ui.ShowDialog("", $"SCP-010-1 — {Chan(w)}: {w.Name}\nCarrying: {carrying}.   Battery {Remote()?.Data.State ?? 0:0}%", opts.ConvertAll(o => o.text).ToArray(),
            pick => { if (pick >= 0 && pick < opts.Count) opts[pick].act(); });
    }

    void GiveMenu(Puppet w)
    {
        var items = new List<ItemNode>();
        foreach (var s in Inv.Slots) if (s != null && s.Data.TempName != "scp010remote") items.Add(s);   // never the remote (to Able or anyone)
        if (items.Count == 0) { Say("You have nothing to give them."); return; }
        if (w.Npc.GlobalPosition.DistanceTo(Player.GlobalPosition) > 2.5f) { Say($"{w.Name} is too far away to hand anything to."); return; }
        var shown = items.GetRange(0, Mathf.Min(items.Count, 8));
        A.Ui.ShowDialog("", $"Give {w.Name}:", shown.ConvertAll(i => i.Data.Name).ToArray(), pick =>
        {
            if (pick < 0 || pick >= shown.Count) return;
            var it = shown[pick];
            if (Inv.SelectedItem == it) Inv.SelectedItem = null;
            Inv.DropItem(it);                 // out of your slots (and off you, if worn)
            it.Data.Picked = true; it.Visible = false;
            w.Items.Add(it);
            Say($"You hand {w.Name} the {it.Data.Name}. Their hand closes on it.", 4);
        });
    }

    void TakeMenu(Puppet w)
    {
        if (w.Npc.GlobalPosition.DistanceTo(Player.GlobalPosition) > 2.5f) { Say($"{w.Name} is too far away. Order them to follow you first."); return; }
        var shown = w.Items.GetRange(0, Mathf.Min(w.Items.Count, 8));
        A.Ui.ShowDialog("", $"Take from {w.Name}:", shown.ConvertAll(i => i.Data.Name).ToArray(), pick =>
        {
            if (pick < 0 || pick >= shown.Count) return;
            var it = shown[pick];
            if (Inv.FreeSlot() < 0) { Say("You cannot carry any more items."); return; }
            w.Items.Remove(it);
            it.Data.Picked = false;
            Inv.PickItem(it);
        });
    }

    void DropAll(Puppet w)
    {
        int i = 0;
        foreach (var it in w.Items)
        {
            float a = i++ * 1.3f;
            it.GlobalPosition = w.Npc.GlobalPosition + new Vector3(Mathf.Cos(a) * 0.35f, 0.2f, Mathf.Sin(a) * 0.35f);
            var b = ToBlitz(it.GlobalPosition);
            it.Data.X = b.X; it.Data.Y = b.Y; it.Data.Z = b.Z;
            it.Data.Picked = false; it.Data.Dropped = 1; it.Data.DropSpeed = 0;
            it.Visible = true;
            it.Wake();
        }
        Say($"{w.Name} opens their hands. {w.Items.Count} item{(w.Items.Count == 1 ? "" : "s")} fall to the floor.", 4);
        w.Items.Clear();
    }

    void Rename(Puppet w, string name)
    {
        w.Name = name.Length > 24 ? name[..24] : name;
        if (w.Scp == "") { w.Npc.Name = w.Name.Replace(".", "").Replace(":", "").Replace("/", ""); w.Npc.DNumber = w.Npc.DNumber; w.Npc.DisplayName = w.Name; }   // the SCPs keep their node names
        if (w.Tag != null) w.Tag.Text = $"{Ch(w)} {w.Name}";
        Say($"{Chan(w)} is now \"{w.Name}\".", 3);
    }

    /// <summary>Scroll wheel (user request 2026-12-09): step through the collars you have a signal
    /// from, like turning the radio's dial; number keys 2-7 go straight to that collar's channel, as
    /// the radio's 1-5 do. Switching this way only picks who the remote talks to: their orders stand.</summary>
    public override bool OnInput(InputEvent e)
    {
        if (!Held) return false;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } mb)
        {
            var live = _wearers.Where(w => (w.Linked || w.Scp != "") && GodotObject.IsInstanceValid(w.Npc) && !w.Npc.IsDead).OrderBy(w => w.Collar).ToList();
            if (live.Count == 0) { Say("No collar is answering the remote.", 2); return true; }
            int i = _tuned == null ? -1 : live.IndexOf(_tuned);
            int step = mb.ButtonIndex == MouseButton.WheelDown ? 1 : -1;
            i = i < 0 ? (step > 0 ? 0 : live.Count - 1) : (i + step + live.Count) % live.Count;
            _remoteCollar = live[i].Collar;
            Retune(quiet: true);
            return true;
        }
        if (e is InputEventKey { Pressed: true, Echo: false } k && k.Keycode >= Key.Key2 && k.Keycode <= Key.Key7)
        {
            _remoteCollar = (int)(k.Keycode - Key.Key0);
            Retune(quiet: true);
            if (_tuned == null) Say($"Collar #{_remoteCollar}: no response.", 2);
            return true;
        }
        return false;
    }

    void Retune(bool quiet = false)
    {
        _tuned = _wearers.Find(w => w.Collar == _remoteCollar && GodotObject.IsInstanceValid(w.Npc) && !w.Npc.IsDead);
        Sfx.Play2D(Player, "SFX\\Interact\\Button2.ogg");
        if (_tuned == null) return;
        if (_tuned.Scp != "" && !_tuned.Controlled) { Take(_tuned); return; }
        if (quiet) { Link(_tuned); Say($"{Chan(_tuned)}: {_tuned.Name} ({StatusText(_tuned)}).", 2); return; }
        _tuned.Mode = Puppet.Cmd.Hold; _tuned.HoldYaw = _tuned.Npc.Yaw;
        Link(_tuned);
        Say($"{Chan(_tuned)}: signal acquired. {_tuned.Name} goes rigid.");
    }

    // ---------------------------------------------------------------- Able and Iris (user 2026-12-20)

    /// <summary>Omega-7's SCPs on the remote: a channel appears while one of them is within ScpPickup of you (and the
    /// remote works); tuned to, it's yours while it stays within ScpRange. Past that, with the remote dead or gone,
    /// Able's own collar failing, or the body gone (recalled, dead), it's let go.</summary>
    void ScpSignals(ItemNode? remote)
    {
        bool live = remote != null && remote.Data.State > 0;
        var pp = Player.GlobalPosition;
        Consider("076", AnnexAble.Alive && !AnnexAble.Rampage ? AnnexAble.Body : null, "Able");
        Consider("105", AnnexOmega7.IrisUp ? AnnexOmega7.Iris : null, "Iris");

        void Consider(string scp, NpcHuman? body, string name)
        {
            var w = _wearers.Find(x => x.Scp == scp);
            if (w != null)
            {
                bool gone = w.Npc != body || !GodotObject.IsInstanceValid(w.Npc) || w.Npc.IsDead;
                float d = gone ? 0 : w.Npc.GlobalPosition.DistanceTo(pp);
                string? why = null;
                if (gone) why = scp == "076" && AnnexAble.Alive && AnnexAble.Rampage ? "SCP-076-2's collar channel goes dead on the remote's screen." : "";
                else if (!live) why = remote == null ? $"Without the remote, {w.Name} is let go." : $"The remote's battery dies. {w.Name} is let go.";
                else if (d > (w.Controlled ? ScpRange : ScpPickup * 1.2f) && !(w.Controlled && w.Mode is Puppet.Cmd.Follow or Puppet.Cmd.Hunt)) why = $"{w.Name} is out of the remote's range, and their own again.";
                if (why != null) { DropScp(w, why); w = null; }
            }
            if (w == null && live && body != null && body.GlobalPosition.DistanceTo(pp) <= ScpPickup)
                _wearers.Add(new Puppet { Npc = body, Scp = scp, Collar = scp == "076" ? 76 : 105, Name = name, Mode = Puppet.Cmd.Hold, HoldYaw = body.Yaw });
        }
    }

    void Take(Puppet w)
    {
        w.Controlled = true;
        w.Mode = Puppet.Cmd.Hold; w.HoldYaw = w.Npc.Yaw;
        w.Npc.ExtraMove = 0;
        if (w.Scp == "076") AnnexAble.Puppeted = true; else AnnexOmega7.IrisPuppeted = true;
        Link(w);
        Say(w.Scp == "076"
            ? "SCP-076-2's control collar answers SCP-010-1. Able stops dead mid-stride, and his eyes find you."
            : "SCP-105's tracking implant answers SCP-010-1. Iris goes rigid, the camera halfway to her eye.", 6);
    }

    /// <summary>Off the remote: back to their own AI (Omega-7's pack; Able's hunt).</summary>
    void DropScp(Puppet w, string why)
    {
        if (w.Controlled) { if (w.Scp == "076") AnnexAble.Puppeted = false; else AnnexOmega7.IrisPuppeted = false; }
        if (w.Controlled && why != "") Say(why, 4);
        ClearMarker(w);
        if (w.Tag != null && GodotObject.IsInstanceValid(w.Tag)) w.Tag.QueueFree();
        if (GodotObject.IsInstanceValid(w.Npc)) w.Npc.ExtraMove = 0;
        if (_tuned == w) _tuned = null;
        _wearers.Remove(w);
    }

    /// <summary>First signal from a collar: give its wearer a colour and a name tag.</summary>
    void Link(Puppet w)
    {
        if (w.Linked) return;
        w.Linked = true;
        w.Color = Palette[(_wearers.FindAll(x => x.Linked).Count - 1) % Palette.Length];
        w.Tag = new Label3D
        {
            Name = "NameTag", Text = $"{Ch(w)} {w.Name}", Position = new Vector3(0, w.Npc.Type == NpcHuman.Kind.Guard ? 1.95f : 1.55f, 0), PixelSize = 0.0015f, FontSize = 40,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Modulate = w.Color, OutlineSize = 8, OutlineModulate = new Color(0, 0, 0, 0.85f),
            NoDepthTest = false, FixedSize = false, VisibilityRangeEnd = 14,
        };
        w.Npc.AddChild(w.Tag);
    }

    void PlaceMarker(Puppet w, Vector3 at)
    {
        ClearMarker(w);
        var m = new Node3D();
        A.AddChild(m);
        m.GlobalPosition = at + Vector3.Up * 0.02f;
        AnnexMesh.Torus(m, Vector3.Zero, 0.35f, 0.03f, AnnexMesh.Solid(w.Color, 0.5f, 0, 2.5f));
        AnnexMesh.Torus(m, Vector3.Zero, 0.15f, 0.02f, AnnexMesh.Solid(w.Color, 0.5f, 0, 2.5f));
        w.Marker = m;
    }

    static void ClearMarker(Puppet w) { if (w.Marker != null && GodotObject.IsInstanceValid(w.Marker)) w.Marker.QueueFree(); w.Marker = null; }

    /// <summary>What the crosshair is on: a floor point (map) and/or a person (NPC layer), up to 25 m.</summary>
    (Vector3? point, NpcHuman? who) Aim()
    {
        var cam = Player.Camera;
        var from = cam.GlobalPosition; var to = from - cam.GlobalBasis.Z * 25f;
        var space = cam.GetWorld3D().DirectSpaceState;
        var ex = new Godot.Collections.Array<Rid> { Player.GetRid() };
        using var hit = space.IntersectRay(ScpcbD.Core.Ray.Q(from, to, 1 | 8, ex));
        if (hit.Count == 0) return (null, null);
        if (hit["collider"].AsGodotObject() is NpcHuman h) return (null, h);
        // allow a near miss on a person standing by the line
        var p = (Vector3)hit["position"];
        NpcHuman? near = null; float best = 0.45f;
        foreach (var w in _wearers)
        {
            if (!GodotObject.IsInstanceValid(w.Npc)) continue;
            var c = w.Npc.GlobalPosition + Vector3.Up * 0.4f;
            float along = (c - from).Dot(-cam.GlobalBasis.Z);
            if (along <= 0 || along > (p - from).Length()) continue;
            float off = (from - cam.GlobalBasis.Z * along - c).Length();
            if (off < best) { best = off; near = w.Npc; }
        }
        return (p, near);
    }

    Vector3 AimPoint() => Aim().point ?? Player.GlobalPosition;

    /// <summary>The remote's screen while it's in your hand.</summary>
    void RemoteHud()
    {
        var r = Inv.SelectedItem;
        if (!Held || r == null) return;
        string line = _tuned == null ? $"CH #{_remoteCollar}  — NO SIGNAL" : $"CH {Ch(_tuned)}  {_tuned.Name}  — {StatusText(_tuned)}";
        A.Ui.RemoteScreen(line + $"\nBATT {r.Data.State:0}%   LMB: orders   Double-click: go there   Wheel / 2-7: channel   RMB: put away", _tuned?.Color ?? new Color(0.5f, 0.9f, 0.5f));
    }

    static string StatusText(Puppet w) => w.Mode switch
    {
        Puppet.Cmd.Follow => "following",
        Puppet.Cmd.Goto => "moving",
        Puppet.Cmd.Hold => w.Npc.EyesClosed ? "staring (blink)" : "staring",
        Puppet.Cmd.Attack => "attacking",
        Puppet.Cmd.Hunt => w.Prey != null ? "hunting" : "guarding you",
        Puppet.Cmd.Panic => "PANICKING",
        _ => "idle",
    } + (w.Items.Count > 0 ? $", carrying {w.Items.Count}" : "");

    // ---------------------------------------------------------------- sneaking and collaring

    static readonly bool CollarLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--collarlog") >= 0;
    bool TryCollar()
    {
        Inv.SelectedItem = null;
        // anyone in reach, the facility's own people too, not only the ones this room spawned; the one you're facing
        // first (user 2026-12-13: "putting the collar on some is impossible sometimes": it took the first in the list,
        // within 1.6 m of the body's centre, and only annex-spawned people)
        var cam = Player.Camera; var fwd = -cam.GlobalBasis.Z;
        NpcHuman? h = null; float bestScore = float.MinValue;
        foreach (var c in A.Humans.Concat(NpcHuman.All).Distinct())   // the annex's own people aren't all in NpcHuman.All
        {
            if (!GodotObject.IsInstanceValid(c) || c.IsDead || !c.Visible || _wearers.Exists(w => w.Npc == c) || c.ScpTag is "076" or "105") continue;
            var d = c.GlobalPosition - Player.GlobalPosition;
            float flat = new Vector2(d.X, d.Z).Length();
            if (CollarLog) GD.Print($"[010] collar candidate {c.Name}: flat {flat:0.00} dy {d.Y:0.00}");
            if (flat > 2.3f || Mathf.Abs(d.Y) > 1.5f) continue;
            var neck = c.GlobalPosition + Vector3.Up * 1.0f - cam.GlobalPosition;
            float aim = neck.Normalized().Dot(fwd);
            if (aim < 0.3f && flat > 1.2f) continue;   // behind you and not right against you
            float score = aim * 2 - flat;
            if (score > bestScore) { bestScore = score; h = c; }
        }
        if (h == null) { Say("There's no one close enough to put it on."); return true; }
        bool helpless = h.KnockedOut > 0 || h.Surrendered;   // down or hands up: no need to sneak
        if (!helpless && !Behind(h)) { Say("They'd see you coming. Get behind them."); return true; }
        if (!helpless && !Player.Crouch && h.Type == NpcHuman.Kind.Guard) { Alert(h); return true; }
        var it = FindSlot("scp010collar");
        if (it != null) Inv.RemoveItem(it);
        int free = 2; while (_wearers.Exists(w => w.Collar == free) && free < 7) free++;
        // one of the facility's people: the collar has the body now, not their own head (out of its group, brain off)
        if (h.Autonomous) { h.Role = ScpcbD.World.Npcs.HumanRole.None; h.Release(); }
        h.KnockedOut = 0; h.Surrendered = false;
        var pw = new Puppet { Npc = h, Collar = free, Mode = Puppet.Cmd.Hold, HoldYaw = h.Yaw, Name = h.Type == NpcHuman.Kind.Guard ? "Guard" : h.DisplayName };
        _wearers.Add(pw);
        Link(pw); // you fitted it: you know its channel
        h.State = 99;
        FitCollar(h);
        if (h == _guard) _guardAlert = false;
        Sfx.Play2D(Player, "SFX\\Interact\\PickItem2.ogg");
        Say($"The collar snaps shut around {h.DisplayName}'s neck. It's #{free}.", 6);
        return true;
    }

    /// <summary>The living human (not the shooter) closest to the crosshair line, within 15 m.</summary>
    NpcHuman? LookedAtHuman(NpcHuman shooter)
    {
        var cam = Player.Camera; var fwd = -cam.GlobalBasis.Z;
        NpcHuman? best = null; float bestDot = 0.97f;
        foreach (var h in A.Humans.Concat(NpcHuman.All).Distinct())
        {
            if (h == shooter || !GodotObject.IsInstanceValid(h) || h.IsDead) continue;
            var to = h.GlobalPosition + Vector3.Up * 0.5f - cam.GlobalPosition;
            if (to.Length() > 15) continue;
            float d = to.Normalized().Dot(fwd);
            if (d > bestDot) { bestDot = d; best = h; }
        }
        return best;
    }

    /// <summary>A collared puppet holding a stare keeps SCP-173 frozen (collars hold the eyes open).</summary>
    bool PuppetsWatch(ScpcbD.World.Npcs.Npc173 scp)
    {
        foreach (var w in _wearers)
        {
            if (w.Mode != Puppet.Cmd.Hold || (w.Scp != "" && !w.Controlled) || !GodotObject.IsInstanceValid(w.Npc) || w.Npc.IsDead || w.Npc.EyesClosed) continue;
            var eye = w.Npc.GlobalPosition + Vector3.Up * 0.8f;
            var to = scp.GlobalPosition + Vector3.Up * 0.6f - eye;
            if (to.Length() > 24) continue;
            float ya = Mathf.DegToRad(w.Npc.Yaw);
            var fwd = new Vector3(-Mathf.Sin(ya), 0, -Mathf.Cos(ya));
            if (fwd.Dot(new Vector3(to.X, 0, to.Z).Normalized()) < 0.55f) continue;
            var hit = scp.GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(eye, eye + to, 1 | DoorNode.DoorLayer));
            if (hit.Count == 0) return true;
        }
        return false;
    }

    ItemNode? FindSlot(string tn) { foreach (var s in Inv.Slots) if (s?.Data.TempName == tn) return s; return null; }

    /// <summary>Is the player behind the NPC (more than ~110 degrees off its facing)?</summary>
    bool Behind(NpcHuman h)
    {
        float ya = Mathf.DegToRad(h.Yaw);
        var fwd = new Vector3(-Mathf.Sin(ya), 0, -Mathf.Cos(ya));
        var to = Player.GlobalPosition - h.GlobalPosition; to.Y = 0;
        return fwd.Dot(to.Normalized()) < -0.15f;   // behind their shoulders (was -0.35, a narrow wedge)
    }

    void Alert(NpcHuman g)
    {
        if (_guardAlert) return;
        _guardAlert = true;
        g.PostIn(this); g.AttackPlayer(); // up from his desk and after you, all over the room
        Sfx.Play3D(g, "SFX\\Character\\MTF\\Stop" + Rand(1, 6) + ".ogg", 12);
        SayNear(g, "\"Hey! Freeze!\"", 3);
    }

    float _guardWalkLog;
    void UpdateGuardSenses(float ft)
    {
        if (!GodotObject.IsInstanceValid(_guard) || _guard.IsDead || _guardAlert || _wearers.Exists(w => w.Npc == _guard)) return;
        _guard.Animate(77, 201, 0.2f);
        float d = _guard.GlobalPosition.DistanceTo(Player.GlobalPosition);
        float ya = Mathf.DegToRad(_guard.Yaw);
        var fwd = new Vector3(-Mathf.Sin(ya), 0, -Mathf.Cos(ya));
        var to = (Player.GlobalPosition - _guard.GlobalPosition); to.Y = 0;
        bool front = fwd.Dot(to.Normalized()) > 0.3f;
        float sight = Player.Crouch ? 4f : 9f;
        bool loud = Player.CurrSpeed > 0.02f && !Player.Crouch && d < 8f;   // sprinting nearby
        if ((front && d < sight) || loud || d < (Player.Crouch ? 0.8f : 1.6f) && !Behind(_guard)) { Alert(_guard); return; }
        // the collared subjects go through the same stealth check: a crouching puppet is hard to see,
        // a walking one is heard. Anyone wearing an SCP gets shot (user 2026-12-08).
        foreach (var w in _wearers)
        {
            var n = w.Npc;
            if (n == _guard || w.Scp != "" || !GodotObject.IsInstanceValid(n) || n.IsDead) continue;
            float dn = _guard.GlobalPosition.DistanceTo(n.GlobalPosition);
            var tn = n.GlobalPosition - _guard.GlobalPosition; tn.Y = 0;
            bool fr = fwd.Dot(tn.Normalized()) > 0.3f;
            bool moving = w.Mode is Puppet.Cmd.Follow or Puppet.Cmd.Goto or Puppet.Cmd.Panic;
            bool heard = moving && !n.Crouching && dn < 6f;
            bool seen = fr && dn < (n.Crouching ? 4f : 9f);
            if ((seen || heard || dn < (n.Crouching ? 0.8f : 1.6f)) && GuardSees(n)) { Engage(w); return; }
        }
    }

    bool GuardSees(NpcHuman n)
    {
        var q = ScpcbD.Core.Ray.Q(_guard.GlobalPosition + Vector3.Up * 1.4f, n.GlobalPosition + Vector3.Up * (n.Crouching ? 0.6f : 1.2f), 1 | ScpcbD.World.DoorNode.DoorLayer,
            new Godot.Collections.Array<Rid> { _guard.GetRid(), n.GetRid(), Player.GetRid() });
        return _guard.GetWorld3D().DirectSpaceState.CastClear(q);
    }

    /// <summary>The guard spots a collared subject: shouts, turns and shoots it.</summary>
    void Engage(Puppet w)
    {
        _guardAlert = true;
        _guardTarget = w.Npc;
        _guardShot = 30; _guardShots = 0;
        Sfx.Play3D(_guard, "SFX\\Character\\MTF\\Stop" + Rand(1, 6) + ".ogg", 12);
        SayNear(_guard, "\"Hey! That one's wearing a collar - drop him!\"", 4);
    }

    NpcHuman? _guardTarget;
    float _guardShot;
    int _guardShots;

    /// <summary>The guard fires at the collared subject until it drops, then goes back on watch.</summary>
    void GuardFire(float ft)
    {
        var t = _guardTarget!;
        if (!GodotObject.IsInstanceValid(_guard) || _guard.IsDead || !GodotObject.IsInstanceValid(t) || t.IsDead)
        {
            _guardTarget = null; _guardAlert = false;
            if (GodotObject.IsInstanceValid(_guard) && !_guard.IsDead) _guard.State = _guard.Chamber != null ? 0 : 99;
            return;
        }
        _guard.State = 99;
        _guard.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(_guard.Yaw), Mathf.DegToRad(YawToward(_guard.GlobalPosition, t.GlobalPosition)), 0.25f));
        _guard.Animate(245, 248, 0.35f);
        _guardShot -= ft;
        if (_guardShot > 0) return;
        _guardShot = 25;
        Sfx.Play3D(_guard, "SFX\\General\\Gunshot.ogg", 35);
        if (!GuardSees(t)) return;
        if (++_guardShots < 3) return;
        t.SetFrame(0); t.State = 8; t.CurrSpeed = 0; t.SetFrame(19); t.IsDead = true; t.Crouching = false;
        Sfx.Play3D(t, "SFX\\General\\BodyFall.ogg", 12);
        var wt = _wearers.Find(x => x.Npc == t);
        if (wt != null && wt == _tuned) { Say("The collar's signal flatlines.", 4); _tuned = null; }
    }

    // ---------------------------------------------------------------- puppets

    readonly List<(NpcHuman h, float f)> _sheet = new();
    bool _forceCrouch;
    NpcHuman? _lootTest;
    int _lootT;

    public override void Tick(float ft)
    {
        if (_guardWalkLog > 0 && ((int)_guardWalkLog % 35) < (int)ft + 1) GD.Print($"guardwalk frame {_guard.Frame:0.0} pos {_guard.GlobalPosition}");
        if (_guardWalkLog > 0) _guardWalkLog -= ft;
        foreach (var (sh, sf) in _sheet) sh.SetFrame(sf);
        if (_forceCrouch) Player.Crouch = true;
        if (_lootTest != null && _lootTest.IsDead && ++_lootT > 0)
        {
            if (_lootT == 60)
            {
                _guardAlert = true; _guard.State = 99; // test: the guard stands down so he doesn't shoot you
                var body = _lootTest.GlobalPosition;
                var from = W(L(body) with { Y = 0.05f } + new Vector3(0, 0, -1.2f));
                Player.Teleport(from, Mathf.Atan2(-(body.X - from.X), -(body.Z - from.Z)));
                Player.SetPitch(-0.9f);
                GD.Print($"loot test: body pack {_lootTest.Pack.Count}, collar on floor {Facility.Items.Exists(i => i.Data.TempName == "scp010collar" && !i.Data.Picked)}, wears {_lootTest.WearsScp}");
            }
            if (_lootT == 90)
            {
                GD.Print($"loot test: body local {L(_lootTest.GlobalPosition)} player local {PlayerLocal} cam {L(Player.Camera.GlobalPosition)}");
                GD.Print($"loot test: closest body {(Inv.ClosestBody == _lootTest ? "the subject" : Inv.ClosestBody?.Body.Name ?? "-")} item {Inv.ClosestItem?.Data.Name ?? "-"}");
                Inv.LootBody(_lootTest);
                GD.Print($"loot test: after search pack {_lootTest.Pack.Count}, slots {string.Join(",", System.Array.FindAll(Inv.Slots, x => x != null).Select(x => x!.Data.Name))}");
            }
        }
        var remote = Remote();
        // the remote never goes to Able (user 2026-12-20): should it ever turn up in his pack, it's back in your hands
        if (AnnexAble.Body is { } ab && ab.Pack.Find(i => i.Data.TempName == "scp010remote") is { } took)
        {
            ab.Pack.Remove(took); took.Data.Picked = false;
            if (Inv.FreeSlot() >= 0) Inv.PickItem(took);
            else { took.GlobalPosition = Player.GlobalPosition + Vector3.Up * 0.3f; took.Visible = true; took.Wake(); }
            remote = Remote();
        }
        ScpSignals(remote);
        if (_tuned != null)
        {
            if (remote == null || remote.Data.State <= 0)
            {
                Say(remote == null ? "Without the remote, the collar's signal fails." : "The remote's battery dies.", 5);
                _tuned.Mode = Puppet.Cmd.Panic; _tuned.PanicTimer = 70 * 12;
                _tuned = null;
            }
            else remote.Data.State = Mathf.Max(0, remote.Data.State - 0.006f * ft);
        }
        // the subjects' meters, only while the remote works (user 2026-12-13: a dead puppet's bar, or all of them once
        // the remote is dead or gone, come off the HUD)
        int row = 0;
        if (remote != null && remote.Data.State > 0)
            foreach (var w in _wearers)
            {
                if (!w.Linked || !GodotObject.IsInstanceValid(w.Npc) || w.Npc.IsDead) continue;
                A.Ui.NpcMeter(row++, $"{Ch(w)} {w.Name}" + (w == _tuned ? "  ◄" : ""), w.Color,
                    w.Npc.EyesClosed ? 0 : w.Npc.BlinkTimer / NpcHuman.BlinkFreq, StatusText(w));
            }
        RemoteHud();
        // out of the collar and alive: SCP-038's copy of you, back from before it was fitted
        _wearers.RemoveAll(w => w.Scp == "" && GodotObject.IsInstanceValid(w.Npc) && !w.Npc.IsDead && !w.Npc.WearsScp && w != _tuned);
        foreach (var w in _wearers)
        {
            var n = w.Npc;
            if (!GodotObject.IsInstanceValid(n) || n.IsDead) continue;
            if (w.Scp != "" && !w.Controlled) continue;   // in range, not tuned to: still Omega-7's
            if (n == _guard && _guardAlert) continue;
            n.State = 99;
            Drive(w, ft);
        }
        // after the puppets moved (and crouched or stood), so the guard sees this tick's pose
        if (_guardTarget != null) GuardFire(ft); else UpdateGuardSenses(ft);
    }

    void Drive(Puppet w, float ft)
    {
        var n = w.Npc;
        bool guard = n.Type == NpcHuman.Kind.Guard;
        // the collar mirrors its controller: when you crouch, every linked subject in Follow/Goto/Hold crouches too
        n.Crouching = !guard && Player.Crouch && w.Mode is Puppet.Cmd.Follow or Puppet.Cmd.Goto or Puppet.Cmd.Hold or Puppet.Cmd.Idle;
        float speed = 0; Vector3? goal = null;
        switch (w.Mode)
        {
            case Puppet.Cmd.Follow:
                if (CatchUp(w, ft)) break;
                if (n.GlobalPosition.DistanceTo(Player.GlobalPosition) > 2.6f) goal = Player.GlobalPosition;
                break;
            case Puppet.Cmd.Hunt:
                if ((w.PreyT -= ft) <= 0 || w.Prey == null || !Hostile(w.Prey)) { w.PreyT = 35; w.Prey = NearestHostile(w.Npc); }
                if (w.Prey != null) { AnnexAble.PuppetAttack(A, w.Prey); return; }
                if (CatchUp(w, ft)) break;
                if (n.GlobalPosition.DistanceTo(Player.GlobalPosition) > 2.6f) goal = Player.GlobalPosition;
                break;
            case Puppet.Cmd.Goto:
                if (new Vector2(n.GlobalPosition.X - w.Target.X, n.GlobalPosition.Z - w.Target.Z).Length() > 0.8f) goal = w.Target;
                else { w.Mode = Puppet.Cmd.Hold; w.HoldYaw = n.Yaw; ClearMarker(w); }
                break;
            case Puppet.Cmd.Hold:
                n.Yaw = Mathf.LerpAngle(Mathf.DegToRad(n.Yaw), Mathf.DegToRad(w.HoldYaw), 0.1f) * 180 / Mathf.Pi;
                break;
            case Puppet.Cmd.Attack:
                if (w.Victim == null || !GodotObject.IsInstanceValid(w.Victim) || w.Victim.IsDead) { w.Mode = Puppet.Cmd.Hold; w.HoldYaw = n.Yaw; break; }
                if (w.Scp == "076") { AnnexAble.PuppetAttack(A, w.Victim); return; }   // runs them down with his blades
                n.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(n.Yaw), Mathf.DegToRad(YawToward(n.GlobalPosition, w.Victim.GlobalPosition)), 0.2f));
                n.Animate(245, 248, 0.35f);
                w.ShotTimer -= ft;
                if (w.ShotTimer <= 0)
                {
                    w.ShotTimer = 25;
                    Sfx.Play3D(n, "SFX\\General\\Gunshot.ogg", 35);
                    if (++w.Shots >= 3)
                    {
                        w.Victim.SetFrame(0); w.Victim.State = 8; w.Victim.CurrSpeed = 0; w.Victim.SetFrame(19); w.Victim.IsDead = true;
                        Sfx.Play3D(w.Victim, "SFX\\General\\BodyFall.ogg", 12);
                        w.Shots = 0;
                    }
                }
                return;
            case Puppet.Cmd.Panic:
                w.PanicTimer -= ft;
                if (w.PanicTimer > 0) { var away = n.GlobalPosition * 2 - Player.GlobalPosition; goal = away; speed = 0.03f; }
                else w.Mode = Puppet.Cmd.Idle;
                break;
        }
        // held up on the way (a door still opening, a tesla gate firing): stand there
        if (goal is { } g0 && !n.PuppetWalk(g0)) goal = null;
        if (goal is { } g)
        {
            if (speed == 0) speed = w.Mode == Puppet.Cmd.Follow && n.GlobalPosition.DistanceTo(Player.GlobalPosition) > 6 ? 0.03f : 0.016f;
            if (n.Crouching) speed = Mathf.Min(speed, 0.012f);
            n.ExtraMove = speed;
            if (w.Scp == "076") AnnexAble.PuppetStep(speed);
            if (n.Crouching) n.Animate(382, 406, speed * 18); // CB's crouched shuffle
            else if (guard) n.Animate(speed > 0.02f ? 39 : 1, speed > 0.02f ? 76 : 38, speed * 18);
            else n.Animate(speed > 0.02f ? 301 : 236, speed > 0.02f ? 319 : 260, speed * 18);
        }
        else
        {
            if (n.Crouching) n.Animate(366, 381, 0.05f, false); // squat down and stay
            else if (guard) n.Animate(77, 201, 0.2f); else n.Animate(210, 235, 0.1f);
        }
    }

    /// <summary>Following and fallen far behind (or a floor apart): after three seconds they jump to a spot near you
    /// out of your sight, as convinced Class-D do (user 2026-12-20). True on the tick they jump.</summary>
    bool CatchUp(Puppet w, float ft)
    {
        var n = w.Npc; var pp = Player.GlobalPosition;
        float flat = new Vector2(pp.X - n.GlobalPosition.X, pp.Z - n.GlobalPosition.Z).Length();
        if (flat <= NpcHuman.CatchUpDistance && Mathf.Abs(pp.Y - n.GlobalPosition.Y) <= 3) { w.FarT = 0; return false; }
        if ((w.FarT += ft) < 70 * 3 || !n.CatchUpToPlayer()) return false;
        w.FarT = 0;
        if (CollarLog) GD.Print($"[010] {w.Name} caught up with the player");
        return true;
    }

    /// <summary>Able's hunt: anyone fighting the player, MTF hunting them, and hostile SCPs he can hurt, within
    /// HuntRange of the player.</summary>
    bool Hostile(Node3D t)
    {
        if (!GodotObject.IsInstanceValid(t) || t.GlobalPosition.DistanceTo(Player.GlobalPosition) > HuntRange) return false;
        if (t is NpcHuman h) return !h.IsDead && !h.Vanished && h.FightsPlayer && !_wearers.Exists(w => w.Npc == h);
        if (t is NpcMtf m) return !m.IsDead && m.State is 1 or 6;
        foreach (var th in NpcHuman.AnnexThreats) if (th.Node == t) return th.IsActive && th.Hostile && th.Target != null && th.Label != "073";
        return false;
    }

    Node3D? NearestHostile(NpcHuman able)
    {
        Node3D? best = null; float bd = float.MaxValue;
        void Try(Node3D t) { if (t == able || !Hostile(t)) return; float d = t.GlobalPosition.DistanceTo(able.GlobalPosition); if (d < bd) { bd = d; best = t; } }
        foreach (var h in NpcHuman.All) Try(h);
        foreach (var m in NpcMtf.All) Try(m);
        foreach (var th in NpcHuman.AnnexThreats) Try(th.Node);
        return best;
    }

    /// <summary>Test (--netround): the remote in the focused player's hand, tuned to the first collar.</summary>
    public ItemNode? NetTestRemote()
    {
        if (_wearers.Count == 0) return null;
        var r = Item("SCP-010-1 Remote", "scp010remote", PlayerLocal + Vector3.Up); r.Data.State = 100; Inv.PickItem(r); Inv.SelectedItem = r;
        _remoteCollar = _wearers[0].Collar; Retune(); if (_tuned != null) _tuned.Mode = Puppet.Cmd.Hold;
        return r;
    }
    public string NetTestState => $"{_tuned?.Name} {_tuned?.Mode}, clicks waiting {_clicks.Count}";

    public override void Test(string arg)
    {
        if (KeepTest(arg)) return;
        if (arg == "alert") { Player.Teleport(W(new Vector3(6, 0.5f, 17)), Mathf.DegToRad(RootYawDeg)); return; }   // in front of the guard's desk (--chamberwatch=none)
        var r = Item("SCP-010-1 Remote", "scp010remote", PlayerLocal + Vector3.Up); r.Data.State = 100; Inv.PickItem(r);
        _remoteCollar = _wearers[0].Collar; Retune();
        if (_tuned != null && arg == "follow") _tuned.Mode = Puppet.Cmd.Follow;
        if (arg.StartsWith("collarfit"))
        {   // a Class-D 2 m in front of you, his back to you; fit a collar (user 2026-12-13: wider reach)
            float dd = arg.Length > 10 && float.TryParse(arg[10..], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 2.0f;
            Player.Teleport(W(new Vector3(3, 0.05f, 4)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi);   // inside, open floor ahead
            var f = (W(new Vector3(3, 0, 9)) - W(new Vector3(3, 0, 4))).Normalized();
            var at = Player.GlobalPosition + f * dd;
            var d = Human(NpcHuman.Kind.ClassD, L(at with { Y = Root.GlobalPosition.Y }), 0, "D-collartest");
            d.Yaw = Mathf.RadToDeg(Mathf.Atan2(-f.X, -f.Z)); d.State = 99;   // looking along f, away from you
            d.GlobalPosition = new Vector3(at.X, d.GlobalPosition.Y, at.Z);   // exactly there (spawning snaps to a free spot)
            var p0 = Player.GlobalPosition; GD.Print($"collarfit: placed, player {L(p0).ToString("0.00")} npc {L(d.GlobalPosition).ToString("0.00")}");
            ((SceneTree)Engine.GetMainLoop()).CreateTimer(0.45).Timeout += () => GD.Print($"collarfit: before use, player {L(Player.GlobalPosition).ToString("0.00")} npc {L(d.GlobalPosition).ToString("0.00")}");
            var col = Item("SCP-010 Collar", "scp010collar", PlayerLocal + Vector3.Up); Inv.PickItem(col);
            Player.Crouch = true;
            ((SceneTree)Engine.GetMainLoop()).CreateTimer(0.5).Timeout += () => { UseItem(col); GD.Print($"collarfit at {dd} m: wearers {_wearers.Count}, msg \"{ScpcbD.Core.Messages.Text}\""); };
        }
        if (_tuned != null && arg == "followfar")
        {   // pathing (user 2026-12-13): follow, then you stand out in the corridor beyond the chamber door
            _tuned.Mode = Puppet.Cmd.Follow;
            if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--puppetcard") >= 0) _tuned.Npc.KeyLevel = 5;
            var w = _tuned; var tree = (SceneTree)Engine.GetMainLoop();
            tree.CreateTimer(1.0).Timeout += () => Player.Teleport(W(new Vector3(5, 0.05f, -3)), Mathf.DegToRad(RootYawDeg));
            for (int i = 1; i <= 12; i++) tree.CreateTimer(1.0 + i * 2).Timeout += () =>
                GD.Print($"followfar: puppet {L(w.Npc.GlobalPosition).ToString("0.0")}, {w.Npc.GlobalPosition.DistanceTo(Player.GlobalPosition):0.0} m from you");
        }
        // clicks: one click (its orders open, it stays put), then a double-click (it goes, no menu)
        if (_tuned != null && arg == "clicks")
        {
            Inv.SelectedItem = r; _tuned.Mode = Puppet.Cmd.Hold; Player.SetPitch(-0.5f);
            var tree = (SceneTree)Engine.GetMainLoop();
            void At(double s, System.Action a) => tree.CreateTimer(s).Timeout += () => a();
            void Log(string what) => GD.Print($"clicks test {what}: menu {A.Ui.DialogOpen}, {_tuned?.Name} {_tuned?.Mode}");
            At(0.5, () => HeldClick(r)); At(0.6, () => Log("0.1 s after a click")); At(1.2, () => Log("0.7 s after a click"));
            At(1.4, () => { A.Ui.CloseDialog(); HeldClick(r); }); At(1.55, () => HeldClick(r)); At(2.2, () => Log("after a double-click"));
        }
        // scroll: a second collar (the guard, #3), the remote in hand, then wheel down x3 and key 2
        if (arg == "scroll")
        {
            FitCollar(_guard); _guard.State = 99;
            var gp = new Puppet { Npc = _guard, Collar = 3, Mode = Puppet.Cmd.Hold, Name = "Guard" };
            _wearers.Add(gp); Link(gp);
            Inv.SelectedItem = r;
            var tree = (SceneTree)Engine.GetMainLoop();
            int n = 0;
            void Ev(InputEvent ev, string what) { tree.CreateTimer(0.3 * ++n).Timeout += () => { Input.ParseInputEvent(ev); tree.CreateTimer(0.05).Timeout += () => GD.Print($"scroll test {what}: tuned #{_tuned?.Collar} {_tuned?.Name}"); }; }
            for (int i = 0; i < 3; i++) Ev(new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Pressed = true }, "wheel down");
            Ev(new InputEventKey { Keycode = Key.Key3, Pressed = true }, "key 3");
            Ev(new InputEventKey { Keycode = Key.Key5, Pressed = true }, "key 5");
        }
        if (_tuned != null && arg == "give")
        {
            // hand the subject a first aid kit and a battery, then check, then make it drop them
            var a1 = Item("First Aid Kit", "firstaid", PlayerLocal + Vector3.Up); Inv.PickItem(a1);
            var a2 = Item("9V Battery", "bat", PlayerLocal + Vector3.Up); Inv.PickItem(a2);
            _tuned.Npc.GlobalPosition = Player.GlobalPosition + Vector3.Forward * 1.2f;
            foreach (var it in new[] { a1, a2 }) { Inv.DropItem(it); it.Data.Picked = true; it.Visible = false; _tuned.Items.Add(it); }
            GD.Print($"give test: {_tuned.Name} carries {_tuned.Items.Count}");
            Rename(_tuned, "Steve");
            Inv.SelectedItem = r;
            Orders(_tuned);
        }
        if (_tuned != null && arg == "goto") { Inv.SelectedItem = r; _tuned.Mode = Puppet.Cmd.Goto; _tuned.Target = W(new Vector3(-6, 0, 8)); PlaceMarker(_tuned, _tuned.Target); }
        if (arg.StartsWith("frames="))
        {
            // contact sheet of the human model's frames (dev aid): one Class-D per frame along the chamber
            var fs = arg[7..].Split(',');
            for (int i = 0; i < fs.Length; i++)
            {
                var h = Human(NpcHuman.Kind.ClassD, new Vector3(-8 + i * 1.1f, 0, 13.5f), 0, "f" + fs[i]);
                h.State = 8; _sheet.Add((h, float.Parse(fs[i])));
            }
        }
        if (_tuned != null && arg == "loot")
        {
            // the subject carries two things, walks into the guard's view, is shot; then you search the body
            foreach (var (nm, tn) in new[] { ("First Aid Kit", "firstaid"), ("Level 2 Key Card", "key2") })
                _tuned.Npc.Stash(Item(nm, tn, PlayerLocal + Vector3.Up));
            _lootTest = _tuned.Npc;
            arg = "guard";
        }
        if (_tuned != null && arg.StartsWith("guard"))
        {
            // put the subject in front of the guard, 6 m out; "guardc" with you crouched (it should go unseen)
            _forceCrouch = arg == "guardc";
            _tuned.Npc.GlobalPosition = _guard.GlobalPosition + (W(new Vector3(6, 0, 17.5f)) - W(new Vector3(6, 0, 13))).Normalized() * 4.5f + Vector3.Up * 0.1f;
            _tuned.Mode = Puppet.Cmd.Hold; _tuned.HoldYaw = _tuned.Npc.Yaw;
        }
        if (_tuned != null && arg is "crouchview" or "standview")
        {
            // the subject and a collared guard side by side in front of you, crouched (or standing): collar and tags must sit on the neck / above the head
            _forceCrouch = arg == "crouchview";
            var fwd = -Player.Camera.GlobalBasis.Z; fwd.Y = 0; fwd = fwd.Normalized();
            var side = fwd.Cross(Vector3.Up);
            _tuned.Npc.GlobalPosition = Player.GlobalPosition + fwd * 2.2f - side * 0.5f;
            _tuned.Mode = Puppet.Cmd.Hold; _tuned.HoldYaw = YawToward(_tuned.Npc.GlobalPosition, Player.GlobalPosition); _tuned.Npc.Yaw = _tuned.HoldYaw;
            FitCollar(_guard);
            var gp = new Puppet { Npc = _guard, Collar = 9, Mode = Puppet.Cmd.Hold, Name = "Guard" };
            _wearers.Add(gp); Link(gp);
            _guard.GlobalPosition = Player.GlobalPosition + fwd * 2.2f + side * 0.5f;
            gp.HoldYaw = _guard.Yaw = YawToward(_guard.GlobalPosition, Player.GlobalPosition);
        }
        // guardwalk: collar the guard (as you'd fit it) and send it 5 m off; logs its animation frame
        if (arg == "guardwalk")
        {
            FitCollar(_guard); _guard.State = 99;
            var gp = new Puppet { Npc = _guard, Collar = 9, Mode = Puppet.Cmd.Goto, Name = "Guard", Target = _guard.GlobalPosition + _guard.GlobalBasis.Z * -5f };
            _wearers.Add(gp); Link(gp);
            _guardWalkLog = 70 * 4;
        }
        if (arg is "able" or "ablerange" or "ablekill" or "iris" or "irisshot" or "irisfar")
        {
            // Omega-7's SCPs on the remote: one of them 4 m in front of you; tune to it, then follow / walk off / attack
            var fwd = -Player.Camera.GlobalBasis.Z; fwd.Y = 0; fwd = fwd.Normalized();
            var at = Player.GlobalPosition + fwd * 4f;
            bool able = arg.StartsWith("able");
            if (able) AnnexAble.Release(A, at, YawToward(at, Player.GlobalPosition));
            else AnnexOmega7.DeployIrisOnly(A, ToBlitz(at + Vector3.Up * 0.7f));
            var tree = (SceneTree)Engine.GetMainLoop();
            NpcHuman? victim = null;
            if (arg == "ablekill") victim = Human(NpcHuman.Kind.ClassD, L(at + fwd * 3f) with { Y = 0 }, 0, "D-ablekill");
            tree.CreateTimer(0.5).Timeout += () =>
            {
                _remoteCollar = able ? 76 : 105; Inv.SelectedItem = r; Retune();
                GD.Print($"scp remote test: tuned {(_tuned == null ? "-" : Chan(_tuned) + " " + _tuned.Name)} controlled {_tuned?.Controlled} able.puppeted {AnnexAble.Puppeted} iris.puppeted {AnnexOmega7.IrisPuppeted}");
                if (_tuned == null) return;
                if (arg is "able" or "iris" or "irisfar") _tuned.Mode = Puppet.Cmd.Follow;
                if (arg == "irisfar") tree.CreateTimer(1.0).Timeout += () => { _tuned.Npc.GlobalPosition = CorridorFar(30) + Vector3.Up * 0.7f; };
                if (arg == "ablekill" && victim != null) { victim.AttackPlayer(false); _tuned.Mode = Puppet.Cmd.Hunt; }
                if (arg == "irisshot") { AnnexIris105.ShootNow(A, at + fwd * 6 + Vector3.Up * 0.4f); }
                if (arg == "ablerange") { _tuned.Mode = Puppet.Cmd.Follow; tree.CreateTimer(1.0).Timeout += () => Player.Teleport(CorridorFar(28) + Vector3.Up * 0.05f, Player.Camera.GlobalRotation.Y); }
                if (arg == "able") tree.CreateTimer(2.0).Timeout += () =>
                {   // feet: his lowest boot point against the floor under him
                    var q = ScpcbD.Core.Ray.Q(_tuned.Npc.GlobalPosition, _tuned.Npc.GlobalPosition + Vector3.Down * 3, 1);
                    var hit = _tuned.Npc.GetWorld3D().DirectSpaceState.Cast(q);
                    float low = float.MaxValue;
                    foreach (var mi in _tuned.Npc.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
                        if (mi.IsVisibleInTree()) low = Mathf.Min(low, mi.GlobalTransform * mi.GetAabb().Position is var p0 ? (mi.GlobalTransform * mi.GetAabb()).Position.Y : low);
                    GD.Print($"scp remote test: able feet lowest mesh y {low:0.000} floor y {(hit.Count > 0 ? ((Vector3)hit["position"]).Y : float.NaN):0.000}");
                };
                for (int i = 1; i <= 6; i++) tree.CreateTimer(i * 1.0).Timeout += () =>
                {
                    var s = _wearers.Find(x => x.Scp != "");
                    GD.Print($"scp remote test: {(s == null ? "no scp channel" : $"{s.Name} {s.Mode} controlled {s.Controlled} {s.Npc.GlobalPosition.DistanceTo(Player.GlobalPosition):0.0} m, y {s.Npc.GlobalPosition.Y:0.0}")} player y {Player.GlobalPosition.Y:0.0} photos {AnnexIris105.Photos.Count} able.puppeted {AnnexAble.Puppeted} iris.puppeted {AnnexOmega7.IrisPuppeted} victim {(victim == null ? "-" : victim.IsDead ? "dead" : "alive")} msg \"{ScpcbD.Core.Messages.Text}\"");
                };
            };
        }
        if (arg == "drop") { Inv.RemoveItem(r); }
        if (arg == "collar") foreach (var w in _wearers) { var c = w.Npc.GetNodeOrNull<Node3D>("Collar"); foreach (var ch in w.Npc.GetChildren()) GD.Print($"  child {ch.Name} {ch.GetType().Name} {(ch is Node3D n3 ? n3.Position.ToString() + " vis " + n3.Visible : "")}");
            GD.Print($"collar test: npc {w.Npc.GlobalPosition} scale {w.Npc.Scale} collar {(c == null ? "MISSING" : c.GlobalPosition.ToString() + " vis " + c.IsVisibleInTree() + " kids " + c.GetChildCount())}"); }
        if (arg.StartsWith("173"))
        {
            // SCP-173 in the chamber; the puppet stares at it while you look away
            var scp = new ScpcbD.World.Npcs.Npc173 { Name = "SCP-173", Player = Player, Facility = Facility, ProcessMode = Node.ProcessModeEnum.Pausable };
            A.AddChild(scp);
            scp.GlobalPosition = W(new Vector3(-6, 0.7f, 15.5f));
            if (_tuned != null) { _tuned.Mode = Puppet.Cmd.Hold; _tuned.HoldYaw = YawToward(_tuned.Npc.GlobalPosition, scp.GlobalPosition) + (arg == "173away" ? 180 : 0); }
            _test173 = scp;
        }
    }

    /// <summary>Test: a point on the annex test corridor's floor about 'd' metres along it from this room's door.</summary>
    Vector3 CorridorFar(float d)
    {
        var door = A.ToLocal(W(new Vector3(0, 0, -1.5f)));
        float x = door.X + d < A.CorridorLength ? door.X + d : door.X - d;
        return A.ToGlobal(new Vector3(x, door.Y, 0));
    }

    public override string Describe() => (_test173 != null ? $"173 at {L(_test173.GlobalPosition):0.0} " : "") + $"crouch {(_tuned?.Npc.Crouching ?? false)} target {(_guardTarget?.Name ?? "-")} shots {_guardShots} remote #{_remoteCollar} tuned {(_tuned?.Npc.Name ?? "-")} {(_tuned?.Mode.ToString() ?? "")} guard {(_guardAlert ? "ALERT" : "calm")} wearers {_wearers.Count}";
}
