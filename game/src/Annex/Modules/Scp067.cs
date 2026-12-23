using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-067 "The Artist's Pen" (FritzWillie). Safe, no level or site stated: Light Containment, Level 2 (the Safe default).
/// A research office (the open felt-lined box with the cork beside it, a writing desk, stacks of drawings, blank notepads)
/// and, behind a one-way mirror, the surveillance room where the monkey tests ran (a knocked-over table, ink scrawled
/// across the mirror).
/// User-approved card 2026-12-14: use the pen with a notepad (double-click it with a pad carried, or drag one onto the
/// other) and the hand writes for ~10 s - no items, doors or weapons, and it can't be stopped - then leaves a readable
/// page, at random: a keypad code the player passed ("forgotten details"), a sketch of the nearest active SCP with a rough
/// map, or D-9341's biography. A small chance per use the nib cuts (light bleeding). Carried uncorked, it leaks and ruins
/// one paper item.
/// </summary>
public sealed class Scp067 : AnnexModule
{
    public override string Number => "067";
    public override string Title => "The Artist's Pen";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 9f;
    public override float Depth => 11f;
    public override int EntranceKey => 2;   // Safe, no level stated: the Level 2 default

    const float H = 3.0f, MirrorZ = 6.6f;
    const float WriteTicks = 70 * 10, LeakTicks = 70 * 90;
    static readonly Vector3 BoxAt = new(-3.6f, 0.79f, 3.0f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    /// <summary>The pen's cork is out (after writing, or pulled by hand): carried like that, it leaks.</summary>
    bool _uncorked;
    float _writeT = -1, _leakT;
    int _pages, _forceKind = -1;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.6f, 0, 1.6f), BoxAt + new Vector3(0, -0.1f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("officewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        // ---- the research office
        Kit.Light(new Vector3(0, H - 0.15f, 2.4f), new Color(1f, 0.95f, 0.86f), 0.85f, 8);
        Kit.Light(new Vector3(0, H - 0.15f, 5.2f), new Color(1f, 0.95f, 0.86f), 0.6f, 6);
        Model("desk", new Vector3(BoxAt.X, 0, BoxAt.Z), -90, true);                       // the pen's desk, against the -x wall
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(BoxAt.X + 0.75f, 0, BoxAt.Z), 90, 1f, false);   // faces the desk
        // the felt-lined oak box, open, its lid back; the cork in a dish beside it
        var oak = AnnexMesh.Solid(new Color(0.5f, 0.34f, 0.2f), 0.75f);
        var felt = AnnexMesh.Solid(new Color(0.2f, 0.32f, 0.18f), 1f);
        Kit.Box(BoxAt + new Vector3(0, 0.025f, 0), new Vector3(0.12f, 0.05f, 0.22f), oak, 1f, false);
        Kit.Box(BoxAt + new Vector3(0, 0.0555f, 0), new Vector3(0.1f, 0.003f, 0.2f), felt, 1f, false);   // the felt lining, proud of the rim
        Kit.Box(BoxAt + new Vector3(-0.07f, 0.09f, 0), new Vector3(0.012f, 0.1f, 0.22f), oak, 1f, false, null, 0).RotationDegrees = new Vector3(0, 0, 20);
        Kit.Cylinder(BoxAt + new Vector3(0.05f, 0.006f, -0.2f), 0.035f, 0.012f, AnnexMesh.Solid(new Color(0.9f, 0.9f, 0.88f), 0.4f), false);
        Kit.Cylinder(BoxAt + new Vector3(0.05f, 0.02f, -0.2f), 0.004f, 0.012f, AnnexMesh.Solid(new Color(0.62f, 0.48f, 0.33f), 1f), false);
        var pen = Item("SCP-067", "pen067", BoxAt + new Vector3(0, 0.07f, 0));
        if (pen != null) pen.RotationDegrees = new Vector3(0, 0, 0);
        // stacks of drawings and blank pads
        var paper = AnnexMesh.Solid(new Color(0.93f, 0.92f, 0.87f), 0.95f);
        Kit.Box(BoxAt + new Vector3(0.05f, 0.04f, 0.45f), new Vector3(0.24f, 0.08f, 0.32f), paper, 1f, false);
        Kit.Box(BoxAt + new Vector3(0.0f, 0.03f, -0.48f), new Vector3(0.22f, 0.06f, 0.3f), paper, 1f, false, null, 8);
        Item("Blank Notepad", "notepad067", BoxAt + new Vector3(0.12f, 0.01f, -0.05f));
        Item("Blank Notepad", "notepad067", new Vector3(hw - 0.5f, 0.92f, 1.6f));
        Doc("Document SCP-067", DocText, BoxAt + new Vector3(0.2f, 0.01f, 0.2f));
        // the cork board over the desk, pinned with sketches
        WallMount(CorkBoard(new Vector3(-hw + 0.012f, 1.6f, BoxAt.Z), 90), "067 cork");
        // a side table and filing cabinet on the +x wall, more drawings
        Kit.Box(new Vector3(hw - 0.5f, 0.45f, 1.6f), new Vector3(0.7f, 0.9f, 1.1f), AnnexMesh.Solid(new Color(0.4f, 0.41f, 0.43f), 0.5f, 0.6f), 1f, true);
        Model("cabinet041", new Vector3(hw - 0.35f, 0, 3.6f), 90, true);
        Model("bookcase", new Vector3(hw - 0.3f, 0, 5.2f), 90, true);
        Kit.Box(new Vector3(hw - 0.5f, 0.93f, 1.4f), new Vector3(0.3f, 0.06f, 0.4f), paper, 1f, false, null, -6);
        // ---- the one-way mirror and the surveillance room behind it
        float doorX = 2.6f;
        Partition(new Vector3(-hw, 0, MirrorZ), new Vector3(hw, 0, MirrorZ), H, wall,
            new AnnexKit.Hole(0.8f, 3.0f, 1.0f, 2.2f, true),
            new AnnexKit.Hole(hw + doorX - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(doorX, 0, MirrorZ), 0, 2);
        WallMount(Kit.Plate("OBSERVATION 067-B\nONE-WAY GLASS", new Vector3(-hw + 4.2f, 2.45f, MirrorZ - WallT / 2 - 0.004f), 180, 0.5f, AnnexPlates.Style.Steel), "067 obs");
        var ink = AnnexMesh.Solid(new Color(0.04f, 0.05f, 0.12f), 0.3f);
        // the glass: struck from the test-room side (the table that went over), a spiderweb of cracks from the impact
        var rng = new System.Random(67);
        float gx0 = -hw + 0.8f;
        foreach (float side in new[] { 0.012f, -0.012f })
            AnnexMesh.Inst(new QuadMesh { Size = new Vector2(2.3f, 1.18f) }, AnnexMeshX.CrackOverlay(), Root,
                new Vector3(gx0 + 1.85f, 1.6f, MirrorZ + side), new Vector3(0, side > 0 ? 0 : 180, 0));
        AnnexMesh.Inst(new QuadMesh { Size = new Vector2(1.1f, 1.0f) }, AnnexMeshX.CrackOverlay(), Root,
            new Vector3(gx0 + 0.65f, 1.55f, MirrorZ + 0.022f), new Vector3(0, 0, 180));
        Kit.Light(new Vector3(-1.0f, H - 0.15f, 8.8f), new Color(0.9f, 0.95f, 1f), 0.55f, 6);
        // the test room: the table on its side, a chair, scattered paper, ink on the floor
        var tableTop = AnnexMesh.Solid(new Color(0.6f, 0.6f, 0.58f), 0.6f);
        var table = new Node3D { Position = new Vector3(-1.4f, 0, 9.0f), RotationDegrees = new Vector3(0, 25, 0) };
        Root.AddChild(table);
        AnnexMesh.Box(table, new Vector3(0, 0.4f, 0), new Vector3(1.2f, 0.8f, 0.04f), tableTop);   // the top, on its edge
        var leg = AnnexMesh.Solid(new Color(0.35f, 0.36f, 0.38f), 0.5f, 0.6f);
        foreach (int sx in new[] { -1, 1 }) foreach (int sy in new[] { 0, 1 })
            AnnexMesh.Box(table, new Vector3(sx * 0.52f, 0.06f + sy * 0.68f, -0.37f), new Vector3(0.04f, 0.04f, 0.7f), leg);   // legs sticking out
        Kit.Collider(new Vector3(-1.4f, 0.4f, 9.0f), new Vector3(1.2f, 0.8f, 0.1f), 25);
        Kit.Box(new Vector3(-1.2f, 0.004f, 8.3f), new Vector3(0.7f, 0.004f, 0.5f), ink, 1f, false, null, 30);
        for (int i = 0; i < 9; i++)
            Kit.Box(new Vector3(-2.6f + (float)rng.NextDouble() * 3.2f, 0.003f + i * 0.0006f, 7.4f + (float)rng.NextDouble() * 3.0f), new Vector3(0.21f, 0.001f, 0.29f), paper, 1f, false, null, rng.Next(360));
        Model("chair048", new Vector3(0.6f, 0, 9.6f), 140, true);
        CamFeed(new Vector3(hw - 0.3f, H + CamFlush, MirrorZ + 0.4f), 135, 25, 0, new Vector3(hw - 0.5f, 1.08f, 1.6f), -90);   // screen into the room
        Doc("Test Log 067-12", TestLog, new Vector3(1.6f, 0.02f, 10.2f));
        var prev = Inventory.ExtraCombine;   // chained: SCP-010's remote battery uses the same hook
        Inventory.ExtraCombine = (inv, sel, target) => Combine(sel, target) || prev?.Invoke(inv, sel, target) == true;
    }

    /// <summary>A cork board pinned with sketches (local position on a wall, yaw turning its face into the room).</summary>
    Node3D CorkBoard(Vector3 at, float yaw)
    {
        var n = new Node3D { Position = at, RotationDegrees = new Vector3(0, yaw, 0) };
        Root.AddChild(n);
        AnnexMesh.Box(n, new Vector3(0, 0, 0.01f), new Vector3(1.4f, 0.9f, 0.02f), AnnexMesh.Solid(new Color(0.62f, 0.45f, 0.3f), 1f));
        var rng = new System.Random(670);
        for (int i = 0; i < 7; i++)
        {
            var c = AnnexMesh.Box(n, new Vector3(-0.55f + i * 0.18f, (float)rng.NextDouble() * 0.4f - 0.2f, 0.026f + i * 0.0006f), new Vector3(0.15f, 0.2f, 0.001f), AnnexMesh.Solid(new Color(0.94f, 0.93f, 0.88f), 0.95f));
            c.RotationDegrees = new Vector3(0, 0, rng.Next(-8, 8));
            AnnexMesh.Box(n, new Vector3(-0.55f + i * 0.18f, c.Position.Y + 0.02f, 0.03f + i * 0.0006f), new Vector3(0.08f, 0.06f, 0.0008f), AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.16f), 0.6f));
        }
        return n;
    }

    // ---------------------------------------------------------------- the pen

    static bool IsPen(ItemNode? i) => i?.Data.TempName == "pen067";
    bool Carrying => Inv.Slots.Any(IsPen);
    ItemNode? Pad => Inv.Slots.FirstOrDefault(s => s?.Data.TempName == "notepad067");

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName == "notepad067")
        {
            if (Carrying) { StartWriting(item); return true; }
            Say("A pad of blank lined paper.", 3);
            Inv.SelectedItem = null;
            return true;
        }
        if (!IsPen(item)) return false;
        Inv.SelectedItem = null;
        if (_writeT >= 0) return true;
        if (Pad is { } pad) { StartWriting(pad); return true; }
        _uncorked = !_uncorked;
        Say(_uncorked ? "You pull the cork off the nib. A bead of ink gathers at the tip at once." : "You push the cork back over the nib.", 4);
        return true;
    }

    /// <summary>Drag the pen onto a notepad (or the pad onto the pen) in the inventory.</summary>
    public bool Combine(ItemNode sel, ItemNode target)
    {
        bool penPad = IsPen(sel) && target.Data.TempName == "notepad067", padPen = sel.Data.TempName == "notepad067" && IsPen(target);
        if (!penPad && !padPen) return false;
        if (_writeT < 0) StartWriting(penPad ? target : sel);
        return true;
    }

    void StartWriting(ItemNode pad)
    {
        Inv.RemoveItem(pad);
        Inv.SelectedItem = null;
        if (Inv.InvOpen) Inv.ToggleInventory();
        _uncorked = true;
        _writeT = 0;
        Player.Playable = false;
        Say("You set the nib to the paper and your hand starts to move on its own. You can't let go.", 5);
        if (Log) GD.Print("[067] writing");
    }

    void TickWriting(float ft)
    {
        if (_writeT < 0) return;
        if (Player.KillTimer < 0) { _writeT = -1; return; }
        Inv.SelectedItem = null;
        if (Inv.InvOpen) Inv.ToggleInventory();
        Player.Playable = false;
        float was = _writeT;
        _writeT += ft;
        if ((int)(was / 70) != (int)(_writeT / 70)) Sfx.Play2D(Player, $"SFX\\Interact\\PickItem0.ogg");
        if (was < WriteTicks / 2 && _writeT >= WriteTicks / 2) Say("The pen scratches on without you. Lines, shapes, words in your handwriting that you aren't thinking.", 4);
        if (_writeT < WriteTicks) return;
        _writeT = -1;
        Player.Playable = true;
        _pages++;
        int kind = _forceKind >= 0 ? _forceKind : Rng.Next(100) switch { < 40 => 0, < 75 => 1, _ => 2 };
        _forceKind = -1;
        var (title, text) = kind switch { 0 => CodePage(), 1 => SketchPage(), _ => BioPage() };
        title = $"{title} #{_pages}";
        AnnexItems.Doc(title, text);
        var it = Item(title, "adoc", PlayerLocal + Vector3.Up);
        if (it != null) Inv.PickItem(it);
        string msg = "Your hand stops. The pen lifts. There's a finished page in front of you.";
        if (Rng.Next(100) < 15)
        {
            Player.Injuries += 0.25f; Player.Bloodloss += 6;
            msg += " The nib has dug into your finger - you're bleeding a little.";
        }
        Say(msg, 6);
        if (Log) GD.Print($"[067] page {_pages}: kind {kind}");
    }

    (string, string) CodePage()
    {
        string code = ScpcbD.Game.KeypadUi.AccessCode;
        if (code == "") return SketchPage();
        return ("Handwritten Page",
            $"keypad - the one you walked past - you weren't looking but you SAW it\n\n        {code}\n\n" +
            "you saw it punched in. Somebody's fingers, four presses, a green light.\nyou forget things. the pen doesn't.");
    }

    (string, string) SketchPage()
    {
        // the nearest other annex SCP, or SCP-173 when it's nearer
        var here = Player.GlobalPosition;
        string who = ""; Vector3 at = here; float best = float.MaxValue;
        foreach (var m in A.Modules)
        {
            if (m == this) continue;
            float d = m.Root.GlobalPosition.DistanceTo(here);
            if (d < best) { best = d; who = $"SCP-{m.Number} ({m.Title.Trim('"')})"; at = m.W(new Vector3(0, 0, m.Depth / 2)); }
        }
        if (Root.GetParent()?.GetParent() is ScpcbD.Game.GameRoot gr && gr.Scp173 is { } s && !s.IsDead && s.Visible && s.GlobalPosition.DistanceTo(here) < best)
        { best = s.GlobalPosition.DistanceTo(here); who = "SCP-173 (the sculpture)"; at = s.GlobalPosition; }
        if (who == "") return BioPage();
        var d2 = at - here; d2.Y = 0;
        // compass direction in the facility's frame (-z = north, as the S-NAV draws it)
        string[] dirs = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
        int oct = Mathf.PosMod(Mathf.RoundToInt(Mathf.RadToDeg(Mathf.Atan2(d2.X, -d2.Z)) / 45f), 8);
        int metres = Mathf.RoundToInt(d2.Length() / 5) * 5;
        string num = who.Split(' ')[0];
        return ("Ink Sketch",
            $"{num}\n\n" +
            "      ||        ||\n" +
            "      ||   X    ||\n" +
            "    ==++========++==\n" +
            "      ||        ||\n" +
            "      ||   o    ||\n" +
            "      ||  /|\\   ||\n" +
            "      ||  / \\   ||\n\n" +
            $"~{Mathf.Max(5, metres)} m {dirs[oct]}");
    }

    static (string, string) BioPage() => ("Handwritten Page",
        "D-9341.\n\n" +
        "~~~~~~~~~~~~~~~~~~~~\n\n" +
        "a courtroom. a sentence that was going to be the rest of your life. then a man in a grey suit who offered you a month. thirty days of testing, a clean record after. nobody has ever been released at the end of the thirty days.\n\n" +
        "today the doors opened by themselves.\n\nyou are not supposed to be alive right now. keep going.");

    // ---------------------------------------------------------------- the leak

    void TickLeak(float ft)
    {
        if (!_uncorked || !Carrying || _writeT >= 0) { _leakT = Mathf.Max(0, _leakT - ft); return; }
        if ((_leakT += ft) < LeakTicks) return;
        _leakT = 0;
        var victim = Inv.Slots.FirstOrDefault(s => s != null && (s.Data.TempName is "adoc" or "paper" or "notepad067" or "badge"));
        if (victim == null) return;
        string name = victim.Data.Name;
        Inv.RemoveItem(victim);
        AnnexItems.Doc("Ink-soaked Paper", "[Blue-black ink has soaked right through it. Whatever was on it is gone.]");
        var it = Item("Ink-soaked Paper", "adoc", PlayerLocal + Vector3.Up);
        if (it != null) Inv.PickItem(it);
        Say($"Your pocket is wet. The uncorked pen has leaked all over the {name} - it's ruined.", 5);
        if (Log) GD.Print($"[067] leak ruined {name}");
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        TickWriting(ft);
        TickLeak(ft);
    }

    public override string Describe() => $"pen {(Carrying ? "carried" : "-")} cork {(_uncorked ? "out" : "in")} write {_writeT / 70:0.0} leak {_leakT / 70:0}s pages {_pages}" + (_sci != null && GodotObject.IsInstanceValid(_sci) ? $" sci@{L(_sci.GlobalPosition):0.0}" : "");
    NpcHuman? _sci;

    public override void Test(string arg)
    {
        if (arg == "sci")
        {
            _sci = Human(NpcHuman.Kind.Clerk, new Vector3(-1.0f, 0, 9.6f), 0, "Dr. Test");
            _sci.MakeAutonomous(HumanRole.Scientist, W(new Vector3(-1.0f, 0, 9.6f)), 3);
            Player.Teleport(W(new Vector3(-3.2f, 1.4f, 1.0f)), 0);
            return;
        }
        void GivePen() { var p = Inv.WorldItems.FirstOrDefault(IsPen); if (p != null && !Carrying) Inv.PickItem(p); }
        void GivePad() { var p = Item("Blank Notepad", "notepad067", PlayerLocal + Vector3.Up); if (p != null) Inv.PickItem(p); }
        switch (arg)
        {
            case "code": case "sketch": case "bio":
                GivePen(); GivePad(); _forceKind = arg == "code" ? 0 : arg == "sketch" ? 1 : 2;
                StartWriting(Pad!); break;
            case "leak":
                GivePen(); _uncorked = true; _leakT = LeakTicks - 70;
                AnnexItems.Doc("Test Paper", "test"); var d = Item("Test Paper", "adoc", PlayerLocal + Vector3.Up); if (d != null) Inv.PickItem(d);
                break;
            case "mirror": Player.Teleport(W(new Vector3(-1.2f, 1.4f, 4.6f)), Mathf.DegToRad(RootYawDeg + 180)); break;
        }
        GD.Print($"[067] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-067

Object Class: Safe

Special Containment Procedures: SCP-067 is kept corked, in its felt-lined oak box, in Research Office 067-A. Testing requires the approval of the researcher in charge; subjects are to be given blank paper only. Written material produced by SCP-067 is to be filed as test output and not acted upon without review. SCP-067 is never to be carried uncorked.

Description: SCP-067 is a pale green fountain pen with a red stripe and an oak shell. When a subject puts its nib to paper, the subject's hand begins to write or draw without the subject's control, for approximately ten seconds; the subject cannot release the pen until it stops.

Output varies. Subjects have produced accurate details they observed but did not consciously register (numbers, faces, codes), sketches of objects and entities they have never seen, and short, precise biographies of themselves - including events they had not disclosed to anyone.

Note: tests with primate subjects (Test Series 067-M) were discontinued. See Observation Room 067-B.";

    const string TestLog = @"Test Log 067-12 (primate series)

Subject: rhesus macaque, 'Ollie'. Paper supplied: 40 sheets.

10:02 Subject given SCP-067. Hand begins to move. Subject calm.
10:03 Output: sheet 1, a detailed drawing of this room. Sheet 2, the observation window - from the OTHER side. Researchers are in the drawing.
10:05 Subject's grip will not release. Ink runs out of paper; subject continues on the table.
10:07 Subject writing on the glass. Facing us. The lines are words.
10:08 Table overturned. Test halted.

The words on the glass have not been cleaned off. Nobody wants to read them closely.";
}
