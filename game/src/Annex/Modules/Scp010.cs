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
/// module is the test.)
/// </summary>
public sealed class Scp010 : AnnexModule
{
    public override string Number => "010";
    public override string Title => "Collars of Control";
    public override float Width => 18f;
    public override float Depth => 18f;

    const float H = 3.6f, Booth = 5f;

    sealed class Puppet
    {
        public NpcHuman Npc = null!;
        public int Collar;
        public enum Cmd { Idle, Follow, Goto, Hold, Panic, Attack }
        public NpcHuman? Victim;
        public float ShotTimer;
        public int Shots;
        public Cmd Mode = Cmd.Idle;
        public Vector3 Target;      // world
        public float HoldYaw, PanicTimer;
        public string Name = "";
        public bool Linked;
        public Color Color = Colors.White;
        public Label3D? Tag;
        public Node3D? Marker;
        public readonly List<ItemNode> Items = new();
    }

    readonly List<Puppet> _wearers = new();
    ScpcbD.World.Npcs.Npc173? _test173;   // everyone wearing a collar
    Puppet? _tuned;                          // the one the remote controls
    int _remoteCollar = 2;
    NpcHuman _guard = null!;
    bool _guardAlert;
    int _collarsLeft = 2;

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
        Item("SCP-010-1 Remote", "scp010remote", new Vector3(-0.8f, 0.05f, 2.2f)).Data.State = 100;
        var locker = Model("locker010", new Vector3(-8.6f, 0, 2.5f), -90, true);
        // the spare collars sit in the open boxes; each one is picked up by looking at it
        foreach (var name in new[] { "Collar3", "Collar6" })
            if (locker.FindChild(name, true, false) is Node3D cn)
            {
                Annex.Clickable? ck = null;
                ck = Click(cn, 2.2f, () => { TakeCollar(cn); if (ck != null) ck.Removed = true; });
            }
        Kit.Plate("SCP-010\nCOLLARS", new Vector3(-8.98f, 2.25f, 2.5f), 90, 0.5f, AnnexPlates.Style.Black);
        Kit.LabelPlate("010", new Vector3(-7.6f, 1.75f, Booth - 0.134f), 180);
        int subjectCollar = Rand(2, 7);
        Doc("SCP-010 Test Log", TestLog(subjectCollar), new Vector3(-6.4f, 0.84f, Booth - 0.92f));
        Doc("Document SCP-010", DocText, new Vector3(-4.0f, 0.84f, Booth - 0.92f));

        // the collared D-class, frozen mid-test
        var d = Human(NpcHuman.Kind.ClassD, new Vector3(-4, 0, 12), 180, "Collared D-class");
        _wearers.Add(new Puppet { Npc = d, Collar = subjectCollar, Mode = Puppet.Cmd.Hold, HoldYaw = d.Yaw, Name = "D-4471" });
        FitCollar(d);

        ScpcbD.World.Npcs.Npc173.WatchedByOthers = PuppetsWatch;
        ScpcbD.Player.Inventory.ExtraCombine = (inv, sel, target) =>
        {
            if (target.Data.TempName != "scp010remote" || sel.Data.TempName is not ("bat" or "battery" or "18vbat")) return false;
            inv.RemoveItem(sel);
            target.Data.State = 100;
            Say("You swap the battery into the remote. The screen lights up.", 5);
            return true;
        };

        // the guard, facing away from the booth door
        _guard = Human(NpcHuman.Kind.Guard, new Vector3(6, 0, 13), 0, "Guard");
        _guard.Yaw = RootYawDeg + 180; // looks toward local +z (away from the doorway at z ~2.4)
        _guard.State = 99;
        Model("desk", new Vector3(7.4f, 0, 14.6f), 180, true);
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
        var c = new Node3D { Name = "Collar", Position = new Vector3(0, n.Type == NpcHuman.Kind.Guard ? 1.12f : 1.08f, -0.01f) };
        AnnexModels.Collar010(c, true);
        n.AddChild(c);
        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--collardebug") >= 0) c.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.05f, Height = 0.1f }, MaterialOverride = AnnexMesh.Solid(new Color(0, 1, 0), 0.5f, 0, 5), Position = new Vector3(0.25f, 0, 0) });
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
    //   left-click the floor          -> the tuned subject walks there and stands (a marker in its colour)
    //   left-click the tuned subject  -> its orders: follow, stay and stare, give/take/drop items, rename, attack
    //   left-click another subject    -> tune to its collar
    //   right-click                   -> put the remote away
    // Every subject you've had a signal from gets its own colour: a blink meter and status on the left
    // (above yours), and its name above its head.

    static readonly Color[] Palette =
    {
        new(0.35f, 0.85f, 1f), new(1f, 0.45f, 0.85f), new(0.55f, 1f, 0.35f),
        new(1f, 0.65f, 0.2f), new(0.7f, 0.55f, 1f), new(1f, 0.92f, 0.3f),
    };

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
        Say(_tuned == null ? "SCP-010-1 in hand. Click a collared subject to tune to it." : $"SCP-010-1 in hand: click the floor to send {_tuned.Name} there, or click them for orders.", 6);
        return true;
    }

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != "scp010remote") return false;
        if (held.Data.State <= 0) { Say("The remote's screen is dead."); return true; }
        Sfx.Play2D(Player, "SFX\\Interact\\Button.ogg");
        var (point, who) = Aim();
        var w = who == null ? null : _wearers.Find(x => x.Npc == who);
        if (w != null)
        {
            if (w != _tuned) { _remoteCollar = w.Collar; Retune(); return true; }
            Orders(w);
            return true;
        }
        if (_tuned == null) { TuneMenu(); return true; }
        if (point is { } p)
        {
            _tuned.Mode = Puppet.Cmd.Goto;
            _tuned.Target = p;
            PlaceMarker(_tuned, p);
            Say($"{_tuned.Name}: moving.", 2);
        }
        return true;
    }

    void TuneMenu()
    {
        var opts = new List<string>();
        for (int c = 2; c <= 7; c++)
        {
            var w = _wearers.Find(x => x.Collar == c && x.Linked);
            opts.Add($"Collar #{c}" + (w != null ? $"  ({w.Name})" : ""));
        }
        A.Ui.ShowDialog("", "SCP-010-1 — select a collar channel.", opts.ToArray(), pick =>
        {
            if (pick < 0) return;
            _remoteCollar = pick + 2;
            Sfx.Play2D(Player, "SFX\\Interact\\Button2.ogg");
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
        opts.Add(("Rename...", () => A.Ui.Prompt($"Name for collar #{w.Collar}:", w.Name, n => { if (n.Trim() != "") Rename(w, n.Trim()); })));
        if (w.Npc.Type == NpcHuman.Kind.Guard)
            opts.Add(("Attack who I'm looking at", () =>
            {
                var target = LookedAtHuman(w.Npc);
                if (target == null) { Say("Look at a target first."); return; }
                w.Mode = Puppet.Cmd.Attack; w.Victim = target; w.ShotTimer = 20;
                Say($"{w.Name} turns on {target.Name}.");
            }));
        opts.Add(("Tune to another collar", TuneMenu));
        string carrying = w.Items.Count == 0 ? "nothing" : string.Join(", ", w.Items.ConvertAll(i => i.Data.Name));
        A.Ui.ShowDialog("", $"SCP-010-1 — collar #{w.Collar}: {w.Name}\nCarrying: {carrying}.   Battery {Remote()?.Data.State ?? 0:0}%", opts.ConvertAll(o => o.text).ToArray(),
            pick => { if (pick >= 0 && pick < opts.Count) opts[pick].act(); });
    }

    void GiveMenu(Puppet w)
    {
        var items = new List<ItemNode>();
        foreach (var s in Inv.Slots) if (s != null && s.Data.TempName != "scp010remote") items.Add(s);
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
            if (System.Array.IndexOf(Inv.Slots, null) < 0) { Say("You cannot carry any more items."); return; }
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
        w.Npc.Name = w.Name.Replace(".", "").Replace(":", "").Replace("/", "");
        if (w.Tag != null) w.Tag.Text = $"#{w.Collar} {w.Name}";
        Say($"Collar #{w.Collar} is now \"{w.Name}\".", 3);
    }

    void Retune()
    {
        _tuned = _wearers.Find(w => w.Collar == _remoteCollar && GodotObject.IsInstanceValid(w.Npc) && !w.Npc.IsDead);
        if (_tuned == null) return;
        _tuned.Mode = Puppet.Cmd.Hold; _tuned.HoldYaw = _tuned.Npc.Yaw;
        Link(_tuned);
        Say($"Collar #{_remoteCollar}: signal acquired. {_tuned.Name} goes rigid.");
    }

    /// <summary>First signal from a collar: give its wearer a colour and a name tag.</summary>
    void Link(Puppet w)
    {
        if (w.Linked) return;
        w.Linked = true;
        w.Color = Palette[(_wearers.FindAll(x => x.Linked).Count - 1) % Palette.Length];
        w.Tag = new Label3D
        {
            Text = $"#{w.Collar} {w.Name}", Position = new Vector3(0, 1.55f, 0), PixelSize = 0.0015f, FontSize = 40,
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
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, 1 | 8, ex));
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
        string line = _tuned == null ? $"CH #{_remoteCollar}  — NO SIGNAL" : $"CH #{_tuned.Collar}  {_tuned.Name}  — {StatusText(_tuned)}";
        A.Ui.RemoteScreen(line + $"\nBATT {r.Data.State:0}%   LMB floor: go   LMB subject: orders   RMB: put away", _tuned?.Color ?? new Color(0.5f, 0.9f, 0.5f));
    }

    static string StatusText(Puppet w) => w.Mode switch
    {
        Puppet.Cmd.Follow => "following",
        Puppet.Cmd.Goto => "moving",
        Puppet.Cmd.Hold => w.Npc.EyesClosed ? "staring (blink)" : "staring",
        Puppet.Cmd.Attack => "attacking",
        Puppet.Cmd.Panic => "PANICKING",
        _ => "idle",
    } + (w.Items.Count > 0 ? $", carrying {w.Items.Count}" : "");

    // ---------------------------------------------------------------- sneaking and collaring

    bool TryCollar()
    {
        Inv.SelectedItem = null;
        foreach (var h in A.Humans)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || _wearers.Exists(w => w.Npc == h)) continue;
            if (h.GlobalPosition.DistanceTo(Player.GlobalPosition) > 1.6f) continue;
            if (!Behind(h)) { Say("They'd see you coming. Get behind them."); return true; }
            if (!Player.Crouch && h.Type == NpcHuman.Kind.Guard) { Alert(h); return true; }
            var it = FindSlot("scp010collar");
            if (it != null) Inv.RemoveItem(it);
            int free = 2; while (_wearers.Exists(w => w.Collar == free) && free < 7) free++;
            var pw = new Puppet { Npc = h, Collar = free, Mode = Puppet.Cmd.Hold, HoldYaw = h.Yaw, Name = h.Type == NpcHuman.Kind.Guard ? "Guard" : h.Name };
            _wearers.Add(pw);
            Link(pw); // you fitted it: you know its channel
            h.State = 99;
            FitCollar(h);
            if (h == _guard) _guardAlert = false;
            Sfx.Play2D(Player, "SFX\\Interact\\PickItem2.ogg");
            Say($"The collar snaps shut around {h.Name}'s neck. It's #{free}.", 6);
            return true;
        }
        Say("There's no one close enough to put it on.");
        return true;
    }

    /// <summary>The living human (not the shooter) closest to the crosshair line, within 15 m.</summary>
    NpcHuman? LookedAtHuman(NpcHuman shooter)
    {
        var cam = Player.Camera; var fwd = -cam.GlobalBasis.Z;
        NpcHuman? best = null; float bestDot = 0.97f;
        foreach (var h in A.Humans)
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
            if (w.Mode != Puppet.Cmd.Hold || !GodotObject.IsInstanceValid(w.Npc) || w.Npc.IsDead || w.Npc.EyesClosed) continue;
            var eye = w.Npc.GlobalPosition + Vector3.Up * 0.8f;
            var to = scp.GlobalPosition + Vector3.Up * 0.6f - eye;
            if (to.Length() > 24) continue;
            float ya = Mathf.DegToRad(w.Npc.Yaw);
            var fwd = new Vector3(-Mathf.Sin(ya), 0, -Mathf.Cos(ya));
            if (fwd.Dot(new Vector3(to.X, 0, to.Z).Normalized()) < 0.55f) continue;
            var hit = scp.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(eye, eye + to, 1 | DoorNode.DoorLayer));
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
        return fwd.Dot(to.Normalized()) < -0.35f;
    }

    void Alert(NpcHuman g)
    {
        if (_guardAlert) return;
        _guardAlert = true;
        g.State = 1; // CB guard: turn and shoot while it can see you
        Sfx.Play3D(g, "SFX\\Character\\MTF\\Stop" + Rand(1, 6) + ".ogg", 12);
        Say("\"Hey! Freeze!\"", 3);
    }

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
        if ((front && d < sight) || loud || d < (Player.Crouch ? 0.8f : 1.6f) && !Behind(_guard)) Alert(_guard);
    }

    // ---------------------------------------------------------------- puppets

    public override void Tick(float ft)
    {
        UpdateGuardSenses(ft);
        var remote = Remote();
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
        int row = 0;
        foreach (var w in _wearers)
        {
            if (!w.Linked || !GodotObject.IsInstanceValid(w.Npc)) continue;
            bool dead = w.Npc.IsDead;
            A.Ui.NpcMeter(row++, $"#{w.Collar} {w.Name}" + (w == _tuned ? "  ◄" : ""), w.Color,
                dead ? 0 : w.Npc.EyesClosed ? 0 : w.Npc.BlinkTimer / NpcHuman.BlinkFreq, dead ? "dead" : StatusText(w));
        }
        RemoteHud();
        foreach (var w in _wearers)
        {
            var n = w.Npc;
            if (!GodotObject.IsInstanceValid(n) || n.IsDead) continue;
            if (n == _guard && _guardAlert) continue;
            n.State = 99;
            Drive(w, ft);
        }
    }

    void Drive(Puppet w, float ft)
    {
        var n = w.Npc;
        bool guard = n.Type == NpcHuman.Kind.Guard;
        float speed = 0; Vector3? goal = null;
        switch (w.Mode)
        {
            case Puppet.Cmd.Follow:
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
        if (goal is { } g)
        {
            n.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(n.Yaw), Mathf.DegToRad(YawToward(n.GlobalPosition, g)), 0.15f));
            if (speed == 0) speed = w.Mode == Puppet.Cmd.Follow && n.GlobalPosition.DistanceTo(Player.GlobalPosition) > 6 ? 0.03f : 0.016f;
            n.ExtraMove = speed;
            if (guard) n.Animate(speed > 0.02f ? 39 : 1, speed > 0.02f ? 76 : 38, speed * 18);
            else n.Animate(speed > 0.02f ? 301 : 236, speed > 0.02f ? 319 : 260, speed * 18);
        }
        else
        {
            if (guard) n.Animate(77, 201, 0.2f); else n.Animate(210, 235, 0.1f);
        }
    }

    public override void Test(string arg)
    {
        var r = Item("SCP-010-1 Remote", "scp010remote", PlayerLocal + Vector3.Up); r.Data.State = 100; Inv.PickItem(r);
        _remoteCollar = _wearers[0].Collar; Retune();
        if (_tuned != null && arg == "follow") _tuned.Mode = Puppet.Cmd.Follow;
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

    public override string Describe() => (_test173 != null ? $"173 at {L(_test173.GlobalPosition):0.0} " : "") + $"remote #{_remoteCollar} tuned {(_tuned?.Npc.Name ?? "-")} {(_tuned?.Mode.ToString() ?? "")} guard {(_guardAlert ? "ALERT" : "calm")} wearers {_wearers.Count}";
}
