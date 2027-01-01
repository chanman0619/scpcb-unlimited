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
/// SCP-117 "Complete Multitool" (Unknown author). User-approved card 2026-12-22, his design: used, the item in the inventory
/// changes by what you're looking at (keypad: hacking device; keycard reader: omni keycard; palm scanner: severed hand; a person
/// or your own wounds: medkit; a guard: P90 with unlimited ammunition; a fire: extinguisher; a flat device: charging lead; an
/// SCP: a steel plate, "THAT'S ROUGH, BUDDY"). Left unused for a minute it folds back into an ordinary multitool.
/// A form is an item template of its own ("SCP-117 (...)") with the real thing's temp name, so everything takes it as that.
/// </summary>
public sealed class Scp117 : AnnexModule
{
    public override string Number => "117";
    public override string Title => "Complete Multitool";
    public override string ObjectClass => "Safe";
    public override float Width => 7f;
    public override float Depth => 8f;
    public override int EntranceKey => 2;

    const float H = 2.9f, Idle = 60;
    public const string Temp = "tool117", Prefix = "SCP-117 (";
    static readonly Vector3 BenchAt = new(0, 0, 6.9f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    sealed class Form { public int Id; public ItemNode Item = null!; public float Left = Idle, State; public bool Cut; public PlayerController? By; }
    readonly List<Form> _forms = new();
    static Scp117? _me;
    float _hackT = -1; DoorNode? _hackDoor;      // each player's own
    Node3D _screw = null!, _pane = null!, _cut = null!, _dirt = null!;
    bool _screwed, _cutOut, _clean;

    public override (Vector3 eye, Vector3 at) Photo => (BenchAt + new Vector3(0, 0, -1.25f), BenchAt + new Vector3(0, 0.98f, -0.12f));
    public override float? PhotoFov => 13;

    // name of the form, temp name it goes by, model, icon
    static readonly (string name, string temp, string icon)[] Shapes =
    {
        ("Hacking Device", "hack117", "hack117"), ("Omni Keycard", "key6", "card117"), ("Severed Hand", "hand", "hand117"), ("Severed Hand B", "hand2", "hand117"),
        ("First Aid Kit", "firstaid", "medkit117"), ("P90", Guns.P90, "p90"), ("Fire Extinguisher", "extinguisher", "extinguisher"),
        ("Charging Lead", "cord117", "cord117"), ("Steel Plate", "plate117", "plate117"),
        ("Odd Screwdriver", "driver117", "driver117"), ("Laser Cutter", "cutter117", "cutter117"), ("Window Nozzle", "nozzle117", "nozzle117"),
    };

    public static void RegisterItems()
    {
        float S = 1f / Units.BlitzToMeters;
        ItemTemplates.Register("SCP-117", Temp, "annexgen:tool117", "annexgen:icon:tool117", "", S).Snd(2);
        foreach (var (name, temp, icon) in Shapes)
            ItemTemplates.Register(Prefix + name + ")", temp, "annexgen:" + icon, "annexgen:icon:" + icon, "", S).Snd(2);
    }

    public override void Build()
    {
        _me = this;
        float hw = Width / 2;
        Shell(AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 2.2f), new Color(1f, 0.95f, 0.88f), 0.8f, 7);
        Kit.Light(new Vector3(0, H - 0.15f, 6f), new Color(1f, 0.97f, 0.92f), 1.1f, 7);
        Model("bench117", BenchAt, 0, true);
        Item("SCP-117", Temp, BenchAt + new Vector3(0, 0.965f, -0.16f));
        Model("pouch117", BenchAt + new Vector3(0.24f, 0.93f, -0.1f), 24);
        WallMount(Kit.Plate("TOOL STAYS IN ITS POUCH\nLOG EVERY USE", new Vector3(0, 2.25f, Depth - 0.004f), 180, 0.8f, AnnexPlates.Style.Caution), "117 rule");

        // the bench of test objects along the left wall: a loose screw, cut glass, a dirty window in its frame
        Model("bench117", new Vector3(-hw + 0.42f, 0, 4.2f), -90, true);
        var plate = Model("screwplate117", new Vector3(-hw + 0.45f, 0.93f, 3.55f), -90); _screw = (Node3D)plate.FindChild("Screw", true, false)!;
        var glass = Model("glass117", new Vector3(-hw + 0.45f, 0.93f, 4.2f), -90); _pane = (Node3D)glass.FindChild("Disc", true, false)!; _cut = (Node3D)glass.FindChild("Hole", true, false)!; _cut.Visible = false;
        var win = Model("window117", new Vector3(-hw + 0.45f, 0.93f, 4.85f), -90); _dirt = (Node3D)win.FindChild("Dirt", true, false)!;
        foreach (var (s, z) in new[] { ("TEST 1\nSCREW", 3.55f), ("TEST 5\nGLASS", 4.2f), ("TEST 20\nWINDOW", 4.85f) })
            WallMount(Kit.Plate(s, new Vector3(-hw + 0.004f, 1.72f, z), 90, 0.32f, AnnexPlates.Style.White), "117 " + s[..6]);

        Model("cabinet041", new Vector3(hw - 0.3f, 0, 6.2f), 90, true);
        Model("shelf109", new Vector3(hw - 0.24f, 0, 4.4f), 90, true);
        Model("desk", new Vector3(2.4f, 0, 1.0f), 180, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(2.4f, 0, 1.85f), 0, 1f, true);
        Doc("Document SCP-117", DocText, new Vector3(2.1f, 0.79f, 1.1f));
        Doc("Document 117-B: Usage Log", UsageLog, new Vector3(2.6f, 0.79f, 1.12f));
    }

    // ---------------------------------------------------------------- what is in front of the user

    static Transform3D Eye(PlayerController p) => p.Camera.GlobalTransform;

    /// <summary>What it would become for the focused player now, and what is said about it; "" = nothing on the tool fits.</summary>
    (string shape, string line) Fit()
    {
        var cam = Eye(Player); var from = cam.Origin; var dir = -cam.Basis.Z;
        var space = Root.GetWorld3D().DirectSpaceState;
        var wall = space.Cast(Ray.Q(from, from + dir * 12, 1 | DoorNode.DoorLayer));
        float reach = wall.Count > 0 ? from.DistanceTo((Vector3)wall["position"]) : 12;

        // the test bench
        foreach (var (at, shape, line) in new[] { (_screw.GlobalPosition, "Odd Screwdriver", "A screwdriver, with a head you've never seen. It fits the loose screw exactly."),
            (_pane.GlobalPosition, "Laser Cutter", "A small cutting head with no lead and no battery. It hums."), (_dirt.GlobalPosition, "Window Nozzle", "A nozzle. It's already dripping soapy water.") })
            if (from.DistanceTo(at) < 2.2f && dir.Dot((at - from).Normalized()) > 0.985f) return (shape, line);

        // a door's own lock
        var door = Player.Act?.ClosestDoor;
        if (door == null)
            door = Facility.Doors.Where(d => GodotObject.IsInstanceValid(d) && d.GlobalPosition.DistanceTo(from) < 3.4f && (d.Data.Code != "" || d.Data.KeyCard != 0)
                    && d.Buttons.Any(b => b != null && dir.Dot((b.GlobalPosition - from).Normalized()) > 0.97f && b.GlobalPosition.DistanceTo(from) < 3.4f && from.DistanceTo(b.GlobalPosition) < reach + 0.4f))
                .OrderBy(d => d.GlobalPosition.DistanceTo(from)).FirstOrDefault();
        if (door != null)
        {
            if (door.Data.Code != "") return ("Hacking Device", "A flat box with a ribbon of contacts folds out. Hold it to the keypad.");
            if (door.Data.KeyCard > 0) return ("Omni Keycard", "Where the knife was there is a keycard. It has no name on it, and no level.");
            if (door.Data.KeyCard < 0) return (door.Data.KeyCard == -1 ? "Severed Hand" : "Severed Hand B", "It is a hand. It's cold, black, and not made of anything you can name.");
        }
        // people and SCPs along the view
        Node3D? who = null; float best = reach;
        void Try(Node3D n, float up, float r)
        {
            if (!GodotObject.IsInstanceValid(n) || !n.Visible || !n.IsInsideTree()) return;
            var c = n.GlobalPosition + Vector3.Up * up; float t = (c - from).Dot(dir);
            if (t < 0.2f || t > best + 0.3f) return;
            var q = from + dir * t;
            if (new Vector2(q.X - c.X, q.Z - c.Z).Length() < r && Mathf.Abs(q.Y - c.Y) < 1f) { best = t; who = n; }
        }
        foreach (var h in NpcHuman.All) if (!h.IsDead) Try(h, 0.25f, 0.4f);
        foreach (var m in NpcMtf.All) if (!m.IsDead) Try(m, 0.25f, 0.4f);
        foreach (var p in Players.All) if (p != Player && p.KillTimer >= 0) Try(p, 0.2f, 0.4f);
        foreach (var m in AnnexVoid.Monsters(A)) Try(m, 0.6f, 0.6f);
        foreach (var b in IMeleeable.All) if (b is ScpBody { Alive: true } sb && ScpcbD.World.VisualStreamer.VisibleInTree(sb)) Try(sb, sb.Height / 2, sb.Radius + 0.15f);
        switch (who)
        {
            case NpcMtf: return ("P90", "It's a gun now. The magazine won't come out, and it weighs as if it were full.");
            case NpcHuman h when ScpAttack.NumberOf(h) != null: return Plate();
            case NpcHuman { Type: NpcHuman.Kind.Guard }: return ("P90", "It's a gun now. The magazine won't come out, and it weighs as if it were full.");
            case NpcHuman or PlayerController: return ("First Aid Kit", "It opens into a first aid kit, sealed and in date.");
            case not null: return Plate();
        }
        var hit = wall.Count > 0 ? (Vector3)wall["position"] : from + dir * 4;
        if (AnnexFires.Near(hit, 1f) is { Out: false } f && f.At.DistanceTo(from) < 9) return ("Fire Extinguisher", "It swells into a red cylinder with a horn. The pin is already out.");
        if (Player.Injuries > 0.4f || Player.Bloodloss > 5) return ("First Aid Kit", "It opens into a first aid kit, sealed and in date. It seems to mean you.");
        if (Flat() != null) return ("Charging Lead", "A charging lead with one plug. The other end isn't connected to anything, and it's warm.");
        return ("", "You open it. Screwdriver, knife, can opener. Nothing here needs more than that.");

        static (string, string) Plate() => ("Steel Plate", "The tool is a steel plate now. Someone has carved a few words into it.");
    }

    /// <summary>The carried device most in need of a charge.</summary>
    ItemNode? Flat() => Inv.Slots.Where(i => i != null && (i.Data.TempName is "radio" or "18vradio" or "nav" && i.Data.State < 60 || i.Data.TempName is "nvgoggles" or "supernv" && i.Data.State < 600))
        .OrderBy(i => i!.Data.State / (i.Data.TempName is "nvgoggles" or "supernv" ? 1000 : 100)).FirstOrDefault();

    public override bool UseItem(ItemNode item)
    {
        string t = item.Data.TempName;
        if (t is Temp or "hack117" && ScpcbD.World.Shafts.FaultSeen(Player) != null) { Inv.SelectedItem = item; Say("Hold it to the panel and click.", 3); return true; }
        if (t == Temp) { Open(item); return true; }
        if (!item.Data.Template.Name.StartsWith(Prefix)) return false;
        var f = Track(item); f.Left = Idle; f.By = Player;
        switch (t)
        {
            case "plate117": Inv.SelectedItem = null; Say("It says: \"THAT'S ROUGH, BUDDY\".", 5); return true;
            case "cord117":
                Inv.SelectedItem = null;
                if (Flat() is { } dev) { dev.Data.State = dev.Data.TempName is "nvgoggles" or "supernv" ? 1000 : 100; Tired(8); Say($"The plug fits the {dev.Data.Template.Name}. A second later it's fully charged.", 5); Worked(Player, item); }
                else Say("There's nothing here to charge.", 3);
                return true;
            case "hack117": Inv.SelectedItem = item; Say("Hold it to a keypad and click.", 3); return true;
            case "driver117" or "cutter117" or "nozzle117": Inv.SelectedItem = item; Bench(t); return true;
        }
        return false;       // the rest are what they look like: the game's own use
    }

    public override bool HeldClick(ItemNode held)
    {
        // a failed lift's panel (user 2026-12-31): it wires it by itself (the panel's screen: EventSystem.LiftPanels)
        if (held.Data.TempName is Temp or "hack117" && ScpcbD.World.Shafts.FaultSeen(Player) != null)
        {
            Tired(10); Say("It opens into a comb of fine contacts and pulls itself into the wiring.", 5); if (held.Data.TempName != Temp) Worked(Player, held); else { Player.Injuries += UseWound; Say(Messages.Text + " SCP-117 has cut your palm open.", 6); } return true;
        }
        if (held.Data.TempName == Temp) { Open(held); return true; }
        return held.Data.TempName is "driver117" or "cutter117" or "nozzle117" && Bench(held.Data.TempName);
    }

    void Open(ItemNode tool)
    {
        int slot = Array.IndexOf(Inv.Slots, tool);
        if (slot < 0) { Say("You'd have to be holding it.", 2); return; }
        var (shape, line) = Fit();
        if (shape == "") { Inv.SelectedItem = null; Say(line, 4); return; }
        var s = Shapes.First(x => x.name == shape);
        var b = ToBlitz(Player.GlobalPosition);
        var it = Facility.SpawnItem(Prefix + shape + ")", s.temp, b.X, b.Y, b.Z);
        AnnexVoid.RemoveItem(A, tool);
        Inv.PutInSlot(it, slot);
        Inv.SelectedItem = s.temp is "plate117" or "cord117" or "firstaid" ? null : it;
        if (s.temp == Guns.P90) { it.Data.State = Guns.P90Mag; it.Data.State2 = 0; }
        Track(it).By = Player;
        Tired(shape == "Steel Plate" ? 5 : 18);
        Sound(AnnexMesh.AssetPath("fold117.wav"), PlayerLocal + Vector3.Up * 0.4f, 5, 0.8f);
        Say(line, 6);
        if (Log) GD.Print($"[117] becomes {shape}");
    }

    /// <summary>What one use costs in blood (user 2026-12-23: "should cause light wound damage per use"). Taking it out costs
    /// nothing (user 2026-12-25): the cut comes when the form first does what it's for, once each time it's unfolded.</summary>
    const float UseWound = 0.2f;

    /// <summary>A form has done its job. The first aid kit never cuts: it's there to heal.</summary>
    public static void Worked(PlayerController? p, ItemNode? item, bool append = true)
    {
        if (p == null || item == null || !GodotObject.IsInstanceValid(item) || !item.Data.Template.Name.StartsWith(Prefix) || item.Data.TempName is "firstaid" or "plate117") return;
        if (_me is not { } m || !GodotObject.IsInstanceValid(m.Root)) return;
        using var __f = Players.FocusOn(p);
        var f = m.Track(item); f.Left = Idle; f.By = p;
        if (f.Cut) return;
        f.Cut = true; p.Injuries += UseWound;
        Say((append && Messages.Text != "" && Messages.Timer > 0 ? Messages.Text + " " : "") + "SCP-117 has cut your palm open.", 6);
        if (Log) GD.Print($"[117] {item.Data.Template.Name} used: injuries {p.Injuries:0.00}");
    }

    /// <summary>Every shape takes a little of whoever holds it (the article: iron, copper, calcium, zinc).</summary>
    void Tired(float n)
    {
        Player.Stamina = Mathf.Max(0, Player.Stamina - n);
    }

    bool Bench(string temp)
    {
        var (node, done) = temp switch { "driver117" => (_screw, _screwed), "cutter117" => (_pane, _cutOut), _ => (_dirt, _clean) };
        if (Player.Camera.GlobalPosition.DistanceTo(node.GlobalPosition) > 2.2f) { Say("There's nothing here it was made for.", 3); return true; }
        if (done) { Say("That's done already.", 2); return true; }
        switch (temp)
        {
            case "driver117": _screwed = true; Sound("SFX\\Interact\\Button2.ogg", L(node.GlobalPosition), 4, 0.6f); Say("Two turns, and the screw sits flush.", 4); break;
            case "cutter117": _cutOut = true; Sound("SFX\\General\\Hiss.ogg", L(node.GlobalPosition), 5, 0.5f); Say("It goes through four centimetres of ballistic glass like warm butter. A perfect disc drops out.", 5); break;
            default: _clean = true; Sound("SFX\\General\\Hiss.ogg", L(node.GlobalPosition), 5, 0.4f); Say("One pass, and there might be no glass in the frame at all.", 4); break;
        }
        Show();
        Worked(Player, Inv.SelectedItem);
        return true;
    }

    void Show()
    {
        _screw.Position = _screw.Position with { Y = _screwed ? 0.012f : 0.03f };
        _cut.Visible = _cutOut; _pane.Visible = !_cutOut; _dirt.Visible = !_clean;
    }

    // ---------------------------------------------------------------- the hacking device (Interaction asks before it opens the keypad)

    /// <summary>The held item works on a keypad: true when it does and the keypad screen should stay shut.</summary>
    public static bool Hack(PlayerController p, DoorNode door)
    {
        if (_me is not { } m || !GodotObject.IsInstanceValid(m.Root) || p.Inv?.SelectedItem?.Data.TempName != "hack117") return false;
        using var __f = Players.FocusOn(p);
        if (m._hackT >= 0) return true;
        m._hackT = 0; m._hackDoor = door;
        if (m._forms.Find(f => f.Item == p.Inv.SelectedItem) is { } form) form.Left = Idle;
        return true;
    }

    void Hacking(float dt)
    {
        if (_hackT < 0) return;
        if (_hackDoor is not { } d || !GodotObject.IsInstanceValid(d) || Player.KillTimer < 0 || Inv.SelectedItem?.Data.TempName != "hack117" || Player.GlobalPosition.DistanceTo(d.GlobalPosition) > 3.6f) { _hackT = -1; return; }
        float was = _hackT; _hackT += dt;
        A.Ui.Progress("RUNNING CODES", Mathf.Clamp(_hackT / 5f, 0, 1));
        if ((int)(was * 5) != (int)(_hackT * 5) && !Player.CantHear) Sfx.Play3D(d, "SFX\\Interact\\Button.ogg", 4, 0.25f);
        if (_hackT < 5) return;
        _hackT = -1;
        if (d.Locked) { Sfx.Play3D(d, "SFX\\Interact\\ScannerUse2.ogg", 6); Say("It finds the code, but the door is sealed from somewhere else.", 5); return; }
        Sfx.Play3D(d, "SFX\\Interact\\ScannerUse1.ogg", 6);
        if (!d.Open) d.Use(null, false);
        Tired(10);
        Say("Four digits settle on its little screen, and the keypad goes green.", 4);
        Worked(Player, Inv.SelectedItem);
        if (Log) GD.Print($"[117] hacked {d.Name}: open {d.Open}");
    }

    // ---------------------------------------------------------------- folding back

    Form Track(ItemNode it)
    {
        var f = _forms.Find(x => x.Item == it);
        if (f == null) _forms.Add(f = new Form { Item = it, Id = it.Data.Id, State = it.Data.State });
        return f;
    }

    float _scanT;
    public override void Tick(float ft)
    {
        // forms a loaded save brought back
        if ((_scanT -= ft) <= 0)
        {
            _scanT = 70 * 2;
            foreach (var i in Facility.Items) if (GodotObject.IsInstanceValid(i) && !i.IsQueuedForDeletion() && i.Data.Template.Name.StartsWith(Prefix)) Track(i);
        }
        foreach (var f in _forms.ToList())
        {
            bool gone = !GodotObject.IsInstanceValid(f.Item) || f.Item.IsQueuedForDeletion();
            var holder = gone ? null : Players.All.FirstOrDefault(p => GodotObject.IsInstanceValid(p) && p.Inv is { } inv && Array.IndexOf(inv.Slots, f.Item) >= 0);
            if (holder != null) f.By = holder;
            if (!gone)
            {
                var d = f.Item.Data;
                if (d.TempName == Guns.P90)
                {
                    if (d.State < Guns.P90Mag) { d.State = Guns.P90Mag; f.Left = Idle; Worked(holder, f.Item, false); }      // it never runs out
                    d.State2 = 0;
                }
                else if (d.State != f.State) { f.State = d.State; f.Left = Idle; Worked(holder, f.Item, false); }
                if (holder != null && holder.UseHit && holder.Inv!.SelectedItem == f.Item) f.Left = Idle;
                if ((f.Left -= ft / 70f) > 0) continue;
            }
            Fold(f, gone, holder);
        }
    }

    void Fold(Form f, bool gone, PlayerController? holder)
    {
        _forms.Remove(f);
        var who = holder ?? (f.By != null && GodotObject.IsInstanceValid(f.By) ? f.By : Player);
        using var __f = Players.FocusOn(who);
        int slot = holder?.Inv is { } hi ? Array.IndexOf(hi.Slots, f.Item) : gone && who.Inv is { } wi ? Array.IndexOf(wi.Slots, null) : -1;
        var at = !gone && holder == null && !f.Item.Data.Picked ? f.Item.GlobalPosition + Vector3.Up * 0.1f : who.GlobalPosition;
        bool sel = who.Inv?.SelectedItem == f.Item;
        var b = ToBlitz(at);
        var tool = Facility.SpawnItem("SCP-117", Temp, b.X, b.Y, b.Z);
        if (!gone)
        {
            // tucked in a wallet or a bag: it folds back in there
            foreach (var c in Facility.Items)
                if (GodotObject.IsInstanceValid(c) && c.Data.InvSlots > 0 && Array.IndexOf(c.Data.SecondInv, f.Item.Data) is >= 0 and var k)
                { c.Data.SecondInv[k] = null; slot = -1; break; }
            AnnexVoid.RemoveItem(A, f.Item);
        }
        if (slot >= 0) { who.Inv!.PutInSlot(tool, slot); if (sel) who.Inv.SelectedItem = null; }
        if (who.GlobalPosition.DistanceTo(at) < 4) { Sound(AnnexMesh.AssetPath("fold117.wav"), L(at), 5, 0.6f); }      // no message (user 2026-12-23): the click is enough
        if (Log) GD.Print($"[117] folds back (slot {slot}, used up {gone})");
    }

    public override void PlayerTick(float ft) => Hacking(ft / 70f);
    public override string[] Afflictions => Array.Empty<string>();
    public override string[] PerPlayer => new[] { "_hackT", "_hackDoor" };

    public override void SaveLive(Dictionary<string, string> into)
    {
        into["Annex117.b"] = $"{(_screwed ? 1 : 0)}{(_cutOut ? 1 : 0)}{(_clean ? 1 : 0)}";
        into["Annex117.f"] = string.Join("|", _forms.Where(f => GodotObject.IsInstanceValid(f.Item)).Select(f => FormattableString.Invariant($"{f.Item.Data.Id};{f.Left:0.0};{(f.Cut ? 1 : 0)}")));
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (from.TryGetValue("Annex117.b", out var b) && b.Length == 3) { _screwed = b[0] == '1'; _cutOut = b[1] == '1'; _clean = b[2] == '1'; Show(); }
        if (!from.TryGetValue("Annex117.f", out var s)) return;
        foreach (var one in s.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = one.Split(';');
            if (Facility.Items.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && i.Data.Id == int.Parse(p[0])) is { } it && it.Data.Template.Name.StartsWith(Prefix))
            {
                var f = Track(it); f.Left = float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture);
                f.Cut = p.Length < 3 || p[2] == "1";   // (an older save: it cut as it was taken out)
            }
        }
    }
    public override string Describe() => $"forms {string.Join(",", _forms.Select(f => $"{(GodotObject.IsInstanceValid(f.Item) ? f.Item.Data.Template.Name : "gone")} {f.Left:0}"))} bench {_screwed}{_cutOut}{_clean}";

    int _tst; NpcHuman? _tn; DoorNode? _td;
    public override int StepTest => 20;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 117 {arg}: {s}");
        _tst++;
        ItemNode? Any() => Inv.Slots.FirstOrDefault(i => i != null && (i.Data.TempName == Temp || i.Data.Template.Name.StartsWith(Prefix)));
        void Look(Vector3 at) { var d = at - Player.Camera.GlobalPosition; Player.YawDeg = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)); Player.PitchDeg = -Mathf.RadToDeg(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length())); }
        if (_tst == 1) { Inv.PickItem(Facility.Items.First(i => i.Data.TempName == Temp)); Player.Stamina = 100; }
        switch (arg)
        {
            case "card" or "code" or "hand":
                if (_tst == 1)
                {
                    _td = Entrance!; _td.Open = false;
                    _td.Data.KeyCard = arg == "card" ? 5 : arg == "hand" ? -1 : 0; _td.Data.Code = arg == "code" ? "1234" : "";
                    Player.Teleport(W(new Vector3(0.75f, 0.7f, 1.3f)), 0);
                }
                if (_tst is 2 or 3) Look(_td!.Buttons.Where(b => b != null).OrderBy(b => b!.GlobalPosition.DistanceTo(Player.GlobalPosition)).First()!.GlobalPosition);
                if (_tst == 4) { UseItem(Any()!); P($"became {Any()?.Data.Template.Name} temp {Any()?.Data.TempName} injuries {Player.Injuries:0.00} selected {Inv.SelectedItem != null} near door {Player.Act?.ClosestDoor != null} stamina {Player.Stamina:0}"); }
                if (_tst == 5) { if (arg == "code") Hack(Player, _td!); else _td!.Use(Inv); }
                if (_tst == 28) { P($"door open {_td!.Open} injuries {Player.Injuries:0.00} msg '{Messages.Text}'"); _forms[0].Left = 0.1f; }
                if (_tst == 30) P($"back to {Any()?.Data.Template.Name} forms {_forms.Count}");
                break;
            case "guard" or "person" or "scp":
                if (_tst == 1)
                {
                    Player.Teleport(W(new Vector3(0, 0.7f, 2)), Mathf.DegToRad(RootYawDeg + 180));
                    _tn = Human(arg == "guard" ? NpcHuman.Kind.Guard : NpcHuman.Kind.Clerk, new Vector3(0, 0, 4.6f), 0, arg == "scp" ? "SCP-9999" : "Test Person"); _tn.State = 99; _tn.NoGun = true;
                }
                if (_tst is 2 or 3) Look(_tn!.GlobalPosition + Vector3.Up * 0.3f);
                if (_tst == 4) { UseItem(Any()!); P($"became {Any()?.Data.Template.Name} rounds {Any()?.Data.State:0} injuries {Player.Injuries:0.00}"); }
                if (_tst == 5 && arg == "guard") { Any()!.Data.State = 3; }
                if (_tst == 6) P($"rounds {Any()?.Data.State:0} injuries {Player.Injuries:0.00}");
                if (_tst == 6 && arg == "scp") { UseItem(Any()!); P(Messages.Text); }
                if (_tst == 7 && arg == "person") Inv.RemoveItem(Any()!);     // used up
                if (_tst == 9) P($"now {Any()?.Data.Template.Name} in slot, forms {_forms.Count}");
                break;
            case "bench":
                var spot = new[] { _screw, _pane, _dirt }[Math.Min(2, (_tst - 1) / 4)];
                if (_tst <= 12 && _tst % 4 == 1) { Player.Teleport(W(L(spot.GlobalPosition) with { Y = 0.7f } + new Vector3(1.0f, 0, 0)), 0); Look(spot.GlobalPosition); }
                if (_tst <= 12 && _tst % 4 == 2) { Look(spot.GlobalPosition); }
                if (_tst <= 12 && _tst % 4 == 3) { UseItem(Any()!); P($"became {Any()?.Data.Template.Name}"); HeldClick(Any()!); }
                if (_tst <= 12 && _tst % 4 == 0) { foreach (var f in _forms) f.Left = 0.01f; }
                if (_tst == 14) P($"injuries {Player.Injuries:0.00} screw {_screwed} cut {_cutOut} clean {_clean} item {Any()?.Data.Template.Name}");
                break;
            case "wound":
                if (_tst == 1) { Player.Injuries = 1.2f; Player.Teleport(W(new Vector3(0, 0.7f, 3)), 0); Player.PitchDeg = 60; }
                if (_tst == 3) { UseItem(Any()!); P($"became {Any()?.Data.Template.Name}"); }
                break;
            case "hold": if (_tst == 2) Inv.SelectedItem = Any(); break;
            // on a failed lift's panel: it opens the cover, wires it by itself, and the lift runs again
            case "lift": if (ScpcbD.World.Shafts.All.Count == 0) break; var ls = ScpcbD.World.Shafts.All[0]; var lp = ls.Panels[0].Node;
                if (_tst == 1) { ls.Broken = true; if (ls.Breaker is { } lb) { lb.Pitch = -80; lb.Refresh(); } Player.Teleport(lp.GlobalPosition + lp.GlobalBasis.Z * 1.0f + Vector3.Down * 0.6f, 0); }
                if (_tst is > 1 and < 5) { Look(lp.GlobalPosition + lp.GlobalBasis.Z * 0.1f); Inv.SelectedItem = Any(); }
                if (_tst == 4) P($"fault seen {ScpcbD.World.Shafts.FaultSeen(Player) != null}, click taken {HeldClick(Any()!)}");
                if (_tst == 5) { ScpcbD.World.LiftPanel.Instance?.Open(ls, true, true); }
                P($"{_tst}s: broken {ls.Broken} wiring open {ScpcbD.World.LiftPanel.Instance?.IsOpen} injuries {Player.Injuries:0.00} | {Messages.Text}"); break;
        }
    }

    const string DocText = @"Item #: SCP-117

Object Class: Safe

Special Containment Procedures: SCP-117 is kept in the small leather pouch it was found in unless it is in use or being studied. The door to its room stays locked. A guard is posted only while the object is in use. Staff judged fit may enter, but anyone suspected of trying to take SCP-117 out without permission is to be searched and reprimanded.

Description: SCP-117 looks like an ordinary multitool of unknown make, found in ███████████, Florida. At first glance only the usual tools are there: screwdriver, knife, can opener. If the user has a task in front of them, then whatever tool they mean to pull out, one perfectly fitted to the job takes its place, however large that tool ought to be. When the job is done and the tool is closed, it can't be found again until the same job comes up.

Document 117-A: Effects of Usage
SCP-117 takes iron, copper, calcium and zinc from the body of whoever is touching it. Gloves make no difference. How much it takes seems to depend on the tool. Users report tiredness first.";

    const string UsageLog = @"DOCUMENT 117-B: USAGE LOG (excerpt)

A loose screw on a metal plate - Screwdriver, though not the standard one.
A piece of bulletproof glass - Laser cutting tool of unknown make. No power source.
A dirty window - A nozzle. Soap and water. Completely clean.
An agent with a broken bone - A small item with a trigger. The injury healed at once.
An uncharged music player - The right end of the right charging lead. The other end went nowhere.
A deck of playing cards, not shuffled - A mechanical shuffler.
A silver dinner fork in perfect condition - No tools could be found on the object.
SCP-138 - A metal plate with the phrase ""THAT'S ROUGH, BUDDY"" carved into it.

Handwritten: It has a sense of humour. I want that noted. It looks at what WE are looking at. - Dr. Climan

Pinned below: To whoever took it down to the checkpoint and pointed it at the card reader: we know. Bring it back.";
}
