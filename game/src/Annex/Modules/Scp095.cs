using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-095 "The Atomic Adventures of Ronnie Ray-Gun" (Wildt). Safe; scans are Level 1 material, so a Level 1 archive
/// office in Light Containment: a locked filing cabinet (its key in the desk drawer) with the three sleeved 1932 comics,
/// a scanner station, the researcher's log, a corkboard of the nine titles advertised on the back pages, "FIND THESE".
/// The three originals are lore. The nine advertised "lost issues" turn up rarely round the facility; each one's panels
/// show something about to happen in THIS run (where SCP-173 is heading, guards in the player's zone, the warhead...).
/// The last two (rarest) read together are a two-page spread showing the escape gate and what waits there.
/// The hero is a generic square-jawed pulp spaceman, not a likeness of anyone. Approved as proposed 2026-12-17.
/// </summary>
public sealed partial class Scp095 : AnnexModule
{
    public override string Number => "095";
    public override string Title => "The Atomic Adventures of Ronnie Ray-Gun";
    public override string ObjectClass => "Safe";
    public override float Width => 7f;
    public override float Depth => 7f;
    public override int EntranceKey => 1;   // the procedures put the scans at Level 1

    const float H = 2.9f;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static readonly Vector3 CabinetAt = new(3.5f - 0.31f - 0.004f, 0, 4.6f), DeskAt = new(-1.6f, 0, 4.4f), ScannerAt = new(1.2f, 0, 7f - 0.4f - 0.004f);   // cabinet back and scanner desk against their walls

    bool _drawerTaken, _cabinetOpen;
    Node3D? _cab;
    float _refresh;
    readonly HashSet<int> _placed = new();

    public override (Vector3 eye, Vector3 at) Photo => (DeskAt + new Vector3(0.1f, 0, 0.95f), DeskAt + new Vector3(0, 0.79f, 0.05f));
    public override float? PhotoFov => 30f;

    /// <summary>The nine lost issues: title, how rare (chance a run has it), and what its panels show (live from the run).</summary>
    public static readonly string[] LostTitles =
    {
        "#4 The Statue That Stalked Space-Station Seven!",
        "#5 Corridors of Corrosion!",
        "#6 The Weeping Giant of Planet Q!",
        "#7 The Plague Doctor of the Purple Nebula!",
        "#8 Turncoat Troopers of the Iron Moon!",
        "#9 The Bomb Beneath Base Zero!",
        "#10 Blackout on Mercury!",
        "#11 The Last Gate! (Part One)",
        "#12 The Last Gate! (Part Two)",
    };
    static readonly float[] Chance = { 0.45f, 0.45f, 0.45f, 0.45f, 0.45f, 0.45f, 0.45f, 0.25f, 0.25f };
    static string IssueName(int i) => "Ronnie Ray-Gun " + LostTitles[i].Split(' ')[0];

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("officewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 3.5f), new Color(1f, 0.96f, 0.88f), 0.85f, 8);
        _drawerTaken = false; _cabinetOpen = Annex.PhotoMode;

        // ---- the desk, its drawer (the cabinet key), the researcher's log
        Model("desk", DeskAt, 180, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", DeskAt + new Vector3(0, 0, 0.75f), 0);
        Kit.Prop("GFX\\map\\Props\\lamp1.x", DeskAt + new Vector3(-0.55f, 0.78f, 0.1f), 0, 1f, false);
        Kit.Prop("GFX\\map\\Props\\mug.x", DeskAt + new Vector3(0.5f, 0.78f, -0.05f), 40, 1f, false);
        ClickBox(DeskAt + new Vector3(-0.52f, 0.6f, 0.36f), new Vector3(0.44f, 0.19f, 0.05f), 1.5f, () =>   // the top drawer of the pedestal, chair side
        {
            if (_drawerTaken) { Say("The drawer holds paper clips and a dried-out pen.", 3); return; }
            _drawerTaken = true;
            Item("Filing Cabinet Key", "key095", DeskAt + new Vector3(-0.45f, 0.8f, 0.2f));
            Sound("SFX\\Interact\\PickItem2.ogg", DeskAt + new Vector3(-0.52f, 0.6f, 0.36f), 4, 0.6f);
            Say("In the drawer, under a stack of index cards: a small key on a paper tag, \"CAB. 095\".", 4);
        });
        Doc("Research Log 095 (Dr. Okafor)", ResearchLog, DeskAt + new Vector3(-0.1f, 0.79f, -0.1f));

        // ---- the locked filing cabinet with the three sleeved originals
        _cab = Model("filing046", CabinetAt, 90, true);   // front toward the room (-x)
        if (_cab.FindChild("Drawer0", true, false) is Node3D top && AnnexModels.Make("keyhole") is { } kh) { kh.Position = new Vector3(0.165f, 0.095f, -0.01f); top.AddChild(kh); }
        WallMount(Kit.Plate("SCP-095\nORIGINALS - DO NOT REMOVE\nFROM SLEEVES", new Vector3(hw - 0.004f, 1.75f, CabinetAt.Z), 270, 0.45f, AnnexPlates.Style.White), "095 cab");
        ClickBox(CabinetAt + new Vector3(-0.33f, 1.15f, 0), new Vector3(0.05f, 0.3f, 0.4f), 1.5f, OpenCabinet, () => !_cabinetOpen);   // the top drawer
        if (Annex.PhotoMode) Model("comic095", CabinetAt + new Vector3(-0.05f, 1.32f, 0), 80);

        // ---- the scanner station
        Model("scanner095", ScannerAt + new Vector3(0, 0.78f, -0.05f), 0);   // lid hinged at the back
        Model("desk", ScannerAt, 0, true);   // knee side toward the room
        Kit.Prop("GFX\\map\\Props\\monitor.x", ScannerAt + new Vector3(-0.48f, 0.78f, 0.15f), 180, 1f, false);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", ScannerAt + new Vector3(0, 0, -0.75f), 180);
        ClickBox(ScannerAt + new Vector3(0, 0.85f, -0.05f), new Vector3(0.25f, 0.06f, 0.2f), 1.4f, Scan);

        // ---- the corkboard: the nine advertised titles
        Model("cork095", new Vector3(-hw + 0.004f, 1.55f, 2.2f), 270);   // face toward the room (+x)
        WallMount(Kit.Plate("FIND THESE\n" + string.Join("\n", LostTitles.Select(t => t)), new Vector3(-hw + 0.03f, 1.55f, 2.2f), 90, 0.95f, AnnexPlates.Style.White), "095 cork");
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(-hw + 0.3f, 0, 5.8f), 270);
        Kit.Prop("GFX\\map\\Props\\boxfile_a.x", new Vector3(-hw + 0.35f, 1.12f, 5.8f), 270, 1f, false);
        DressOffice(hw);
        Doc("Document SCP-095", DocText, new Vector3(DeskAt.X + 0.45f, 0.79f, DeskAt.Z + 0.12f));

        // the three originals and the nine lost issues are documents; the lost ones' text is the run's
        for (int i = 0; i < 3; i++) AnnexItems.Comic(Originals[i].name, Originals[i].text);
        for (int i = 0; i < LostTitles.Length; i++) AnnexItems.Comic(IssueName(i), "");
        RegisterBooks();
        Refresh();
        if (!Annex.PhotoMode) ScatterIssues();
    }

    void OpenCabinet()
    {
        if (Inv.SelectedItem?.Data.TempName is not ("key095" or "scp005" or Scp133.Temp)) { Say(KeyInPocket("key095") ? "Locked. You have the key: take it in your hand first." : "Locked. A small brass lock in the top drawer.", 3); return; }
        Scp133.Spend(Player, _cab ?? Root);
        Inv.SelectedItem = null;
        _cabinetOpen = true;
        Sound("SFX\\Interact\\PickItem2.ogg", CabinetAt + new Vector3(-0.3f, 1.2f, 0), 4, 0.7f);
        // the top drawer slides out 35 cm; its floor is made solid so the three sleeved comics lie in it
        if (_cab?.FindChild("Drawer0", true, false) is Node3D dr) dr.Position += new Vector3(0, 0, -0.35f);
        var floor = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.54f, 0.01f, 0.4f) }, Position = CabinetAt + new Vector3(-0.38f, 1.03f, 0) });
        Root.AddChild(floor);
        for (int i = 0; i < 3; i++) Item(Originals[i].name, "adoc", CabinetAt + new Vector3(-0.52f + i * 0.13f, 1.08f, -0.08f + i * 0.07f));
        Say("The top drawer slides out. Three comic books in archival sleeves, the covers bright as the day they were printed.", 5);
    }

    void Scan()
    {
        var comic = Inv.SelectedItem;
        if (comic == null || !(comic.Data.Name.StartsWith("Ronnie Ray-Gun") || Originals.Any(o => o.name == comic.Data.Name)))
        { Say("A flatbed scanner, lid up. A note taped to it: \"SCANS ARE LEVEL 1. ORIGINALS STAY IN THE ROOM.\" (Hold a comic and click.)", 5); return; }
        Sound("SFX\\Interact\\Button.ogg", ScannerAt + new Vector3(0, 0.85f, 0), 4, 0.6f);
        bool lost = comic.Data.Name.StartsWith("Ronnie Ray-Gun");
        Say(lost ? "The scan comes up on the monitor - and the panels on the screen are not quite the panels on the page. They've already moved on." :
                   "The scan matches the archive copy line for line. Just a comic.", 5);
    }

    /// <summary>A run's lost issues: each by its chance, at a random spot in a random CB room (not the annex).</summary>
    void ScatterIssues()
    {
        var rooms = Facility.Layout.Rooms.Where(r => Facility.RoomNodes.ContainsKey(r) && !r.Template.Name.StartsWith("gate") && !r.Template.Name.Contains("pocket")
            && !r.Template.Name.Contains("dimension") && !r.Template.Name.StartsWith("checkpoint") && r.Template.Name != "room173" && r.Template.Name != "start").ToList();
        if (rooms.Count == 0) return;
        const float RS = 8f / 2048f;
        for (int i = 0; i < LostTitles.Length; i++)
        {
            if (Rng.NextDouble() >= Chance[i] && System.Array.IndexOf(CmdArgs.All, "--095all") < 0) continue;
            var r = rooms[Rng.Next(rooms.Count)];
            var b = Facility.RoomNodes[r].GlobalPosition / K;
            Facility.SpawnItem(IssueName(i), "adoc", b.X + Rnd(-80, 80) * RS, b.Y + 120 * RS, -b.Z + Rnd(-80, 80) * RS);
            _placed.Add(i);
            if (Log) GD.Print($"[095] lost issue {LostTitles[i]} in {r.Template.Name}");
        }
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        _refresh -= ft;
        if (_refresh <= 0) { _refresh = 70 * 4; Refresh(); }
    }

    /// <summary>Rewrites the lost issues' pages from what is happening now (they change while you hold them).</summary>
    void Refresh()
    {
        for (int i = 0; i < LostTitles.Length; i++) AnnexItems.DocText[IssueName(i)] = Issue(i);
    }

    // ---------------------------------------------------------------- what the panels show

    static string Zone(int z) => z switch { 1 => "the Heavy Containment levels", 2 => "the Entrance offices", _ => "the Light Containment levels" };

    /// <summary>Where a world position is from the player, in pulp words.</summary>
    string Where(Vector3 at)
    {
        var p = Player.GlobalPosition;
        var d = at - p; d.Y = 0;
        float m = d.Length();
        string dir = Mathf.Abs(d.X) > Mathf.Abs(d.Z) ? (d.X > 0 ? "east" : "west") : (d.Z < 0 ? "north" : "south");
        var room = Facility.RoomAt(at);
        string zone = room != null ? Zone(room.Zone) : "the dark between the stars";
        return m < 15 ? "RIGHT BEHIND OUR HERO" : $"in {zone}, {m:0} metres {dir} of our hero";
    }

    List<Node3D> Scps()
    {
        var list = new List<Node3D>();
        var root = NpcHuman.All.FirstOrDefault(GodotObject.IsInstanceValid)?.GetParent();
        if (root == null) return list;
        foreach (var c in ScpcbD.World.Npcs.ScpNodes.Under(root)) if (c is Npc173 or Npc106 or Npc049 or Npc096) list.Add((Node3D)c);
        return list;
    }

    public override string Describe() => $"drawer {_drawerTaken} cabinet {_cabinetOpen} lost issues in map: {string.Join(",", _placed.Select(i => i + 4))}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "all":
                for (int i = 0; i < LostTitles.Length; i++) Item(IssueName(i), "adoc", new Vector3(-1.2f + (i % 5) * 0.5f, 0.1f, 2.2f + (i / 5) * 0.5f));
                Player.Teleport(W(new Vector3(-0.2f, 0, 1.0f)), Mathf.DegToRad(RootYawDeg + 180)); Player.PitchDeg = 50;   // looking down at them
                break;
            case "inv":   // comics in the inventory, open (their icons)
                for (int i = 0; i < 4; i++) Inv.PickItem(Item(IssueName(i), "adoc", PlayerLocal + Vector3.Up));
                Inv.PickItem(Item(Originals[0].name, "adoc", PlayerLocal + Vector3.Up));
                if (!Inv.InvOpen) Inv.ToggleInventory();
                break;
            case "play": { var w = W(CabinetAt + new Vector3(-0.3f, 1.1f, 0)); GD.Print("[cross] 095 play: " + A.PressAt(w) + ": " + ScpcbD.Core.Messages.Text); var k = Item("Filing Cabinet Key", "key095", PlayerLocal + new Vector3(0, 0.3f, 0)); Inv.PickItem(k); Inv.SelectedItem = k; Inv.OnUsed(); GD.Print($"[cross] 095 play: held {Inv.SelectedItem?.Data.TempName}, " + A.PressAt(w) + ": " + ScpcbD.Core.Messages.Text); break; }
            case "key": Item("Filing Cabinet Key", "key095", PlayerLocal + new Vector3(0, 0.3f, 0)); break;
            case "office": Player.Teleport(W(new Vector3(0, 0, 2.2f)), Mathf.DegToRad(RootYawDeg + 180)); break;
        }
        Refresh();
        GD.Print($"[095] test {arg}: {Describe()}");
        for (int i = 0; i < LostTitles.Length; i++) GD.Print($"[095] {LostTitles[i]}: " + AnnexItems.DocText[IssueName(i)].Replace("\n", " | "));
    }

    static readonly (string name, string text)[] Originals =
    {
        ("Ronnie Ray-Gun #1: Space Admiral Carter", @"THE ATOMIC ADVENTURES OF RONNIE RAY-GUN
#1 - SPACE ADMIRAL CARTER
Copyright 1932 - 10 CENTS

PANEL 1: The rocket-ship VALIANT streaks past Saturn's rings. RONNIE RAY-GUN, square jaw, fishbowl helmet, ray-gun on his hip, stands at the wheel.
PANEL 2: SPACE ADMIRAL CARTER on the view-screen: ""Ronnie! The Venusian fleet has crossed the Neutral Line!""
PANEL 3-8: Ronnie outflies, out-thinks and finally out-punches the Venusian commander in a duel on the hull of the enemy flagship.
LAST PANEL: ADMIRAL CARTER pins a medal on Ronnie. RONNIE: ""Just doing my job, Admiral. The galaxy needs a man who doesn't blink.""

BACK PAGE: ""COMING SOON! NINE ALL-NEW ADVENTURES!"" - a list of nine titles, none of which were ever published."),
        ("Ronnie Ray-Gun #2: Space Assassin!", @"THE ATOMIC ADVENTURES OF RONNIE RAY-GUN
#2 - SPACE ASSASSIN!
Copyright 1932 - 10 CENTS

PANEL 1: A masked figure in a black space-suit creeps through the corridors of Space Station Seven.
PANEL 2: RONNIE, on watch: ""Funny... I could've sworn that hatch was closed.""
PANEL 3-9: The assassin strikes at the President of the Earth Federation. Ronnie takes the shot meant for him on his chest-plate and chases the assassin through the station's reactor.
LAST PANEL: The assassin unmasked - the station's own security chief. RONNIE: ""Sometimes the danger's already inside the walls.""

BACK PAGE: the same list of nine titles. One of them has been circled in pencil."),
        ("Ronnie Ray-Gun #3: Jungle Planet!", @"THE ATOMIC ADVENTURES OF RONNIE RAY-GUN
#3 - JUNGLE PLANET!
Copyright 1932 - 10 CENTS

PANEL 1: The VALIANT crash-lands in a steaming jungle of purple ferns.
PANEL 2: RONNIE: ""Atmosphere's breathable. Wildlife... less so.""
PANEL 3-9: Ronnie and his crew fight their way across the jungle, escape a carnivorous swamp, and befriend the planet's lizard-people by repairing their sacred machine.
LAST PANEL: Lift-off. RONNIE, looking back: ""Every place has a way out, if you're brave enough to look for it.""

BACK PAGE: the list of nine titles. Under it, in a child's handwriting: ""find them all"".")
    };

    const string DocText = @"Item #: SCP-095

Object Class: Safe

Special Containment Procedures: The three original issues of SCP-095 are kept in sleeves in the locked filing cabinet of Archive Office 095, Light Containment. Digital scans may be viewed by Level 1 personnel; the originals may not leave the office. Any comic matching the nine titles advertised on the back pages is to be secured and brought to the office for scanning.

Description: SCP-095 is a series of three comic books titled ""The Atomic Adventures of Ronnie Ray-Gun"", copyright 1932, by an unknown publisher. The three issues are ordinary in content. Each back page advertises nine further issues, none of which were ever printed.

Copies of these nine issues have nonetheless been recovered from inside Foundation facilities on several occasions, typically during containment breaches. Their panels depict events at the facility in which they were found, a short time before those events occur. The panels change while the issue is being held. Scans of recovered issues do not change.

Addendum: Two of the nine are a two-part story. Read together, their centre pages form a single spread.";

    const string ResearchLog = @"Research Log 095 - Dr. A. Okafor

03/11: Recovered issue #6 from the floor of Heavy Containment corridor 4 during the drill. The panels showed SCP-096 in a corridor that, at the time, it was not in. Four hours later it was.

03/12: Issue #6 now shows its cell. Empty. The scan from yesterday hasn't changed. The original has.

03/19: Asked for a search team. Denied. ""We are not sending D-class to look for comic books during a breach."" That is, of course, the only time they turn up.

04/02: Put the corkboard up. If anyone finds one - FIND THESE - bring it here. Do not read it in a corridor. Read it somewhere you can hide.

04/02 (later): I keep the drawer key in the desk. Nobody steals comics.";
}
