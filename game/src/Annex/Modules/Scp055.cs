using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-055 "[unknown]" (qntm and CptBellman). An HCZ door the S-NAV never shows, a "NO GUARDS POSTED" sign, a heavy
/// self-closing door on bearings. Past it, a 5 x 5 x 2.5 m cement room inside a Faraday cage - which nobody remembers.
/// Step in and it hard-cuts: you're back in the corridor, the door swinging shut, your watch twenty-odd minutes on,
/// holding something from inside that you don't remember taking; its document is blank when you look again. Each visit
/// costs sanity. Wedge the door open (the rubber wedge on the shelf) and each visit lasts a moment longer: a fragment
/// you can keep. Staff notes listing what it is NOT lie about the facility; collect them all for the pinned summary.
/// It never kills.
/// </summary>
public sealed class Scp055 : AnnexModule
{
    public override string Number => "055";
    public override string Title => "[unknown]";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Keter";
    public override float Width => 8f;
    public override float Depth => 8f;
    public override int EntranceKey => 4;   // the article names no clearance: Keter class default, Level 4

    const float H = 2.5f, Threshold = 0.9f;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    int _visits, _fragments, _minutesLost;
    bool _wedged, _cutting, _notesDone;
    float _cutT, _insideT, _closeT;
    readonly List<ItemNode> _notes = new();

    static readonly string[] Negations =
    {
        "It is not round.", "It is not alive. (Probably.)", "It is not dangerous? (Disputed - see 055-2.)", "It is not a liquid.",
        "It is not larger than the room.", "It is not new. It was here before the cage.",
    };

    static readonly string[] Fragments =
    {
        "You remember the light being wrong in there. Not dim. Wrong.",
        "You remember the floor. Grey cement. And something on it that the floor didn't touch.",
        "You remember turning round because you'd heard your name. You remember deciding not to.",
        "You remember a smell like a power cable. You remember it wasn't the cage.",
        "You remember that it was not round. You're sure of that. You have nothing else.",
        "You remember thinking: I've been here before. Many times. I always forget.",
    };

    static readonly (string name, string temp)[] Keepsakes =
    {
        ("Origami", "misc"), ("Playing Card", "misc"), ("9V Battery", "bat"), ("Electronical components", "misc"), ("Empty Cup", "emptycup"), ("Strange Bottle", "veryfinefirstaid"),
    };

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(1.6f, 0, -1.4f), new Vector3(0, 1.2f, 1.0f));

    public override void Build()
    {
        float hw = Width / 2;
        var cement = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), cement, AnnexKit.Mat("concretefloor.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 4f), new Color(0.85f, 0.85f, 0.8f), 0.5f, 6);
        // the Faraday cage: a copper grid a hand's breadth in from every wall and the ceiling
        var copper = AnnexMesh.Solid(new Color(0.55f, 0.35f, 0.22f), 0.5f, 0.7f);
        for (float x = -hw + 0.4f; x < hw - 0.2f; x += 0.5f)
            Kit.Box(new Vector3(x, H - 0.09f, Depth / 2 + WallT / 2), new Vector3(0.012f, 0.012f, Depth - WallT - 0.3f), copper, 1f, false);
        foreach (int s in new[] { -1, 1 })
            for (float y = 0.3f; y < H - 0.1f; y += 0.5f)
                Kit.Box(new Vector3(s * (hw - 0.12f), y, Depth / 2 + WallT / 2), new Vector3(0.012f, 0.012f, Depth - WallT - 0.3f), copper, 1f, false);
        // nothing else: the room is empty, as far as anyone can say
        // outside: the sign over a shelf with the document and the wedge (left of the door: the poster is on the right)
        WallMount(Kit.Plate("NO GUARDS POSTED", new Vector3(-1.6f, 1.6f, -0.005f), 180, 0.55f, AnnexPlates.Style.Black), "055 sign");
        Kit.Box(new Vector3(-1.4f, 1.0f, -0.16f), new Vector3(0.6f, 0.03f, 0.25f), AnnexKit.Mat("wood.jpg"), 1f, true);
        Doc("Document SCP-055", DocText, new Vector3(-1.55f, 1.03f, -0.16f));
        Item("Door Wedge", "wedge055", new Vector3(-1.25f, 1.05f, -0.16f));
        // the notes: scattered about the facility near here (on the map), or round the door in the test wing
        ScatterNotes();
        // the S-NAV never shows this room
        var c = W(new Vector3(0, 0, Depth / 2));
        const float K = Units.BlitzToMeters;
        if (A.InGrid) ScpcbD.Game.InventoryUi.NavHidden.Add(((int)Mathf.Round(c.X / (8 * K)), (int)Mathf.Round(-c.Z / (8 * K))));
    }

    /// <summary>The pinned note's template: made with the module, so a save holding the note loads it (it used to exist only
    /// once the notes were done, and a load left it out - then hung).</summary>
    static void RegisterPinned() => AnnexItems.Doc("SCP-055: What It Is Not (pinned)", "PINNED NOTE - SCP-055\n\n" + string.Join("\n", Negations) + "\n\nWe do not know what it is. We know a great deal about what it isn't. Pin this by the door. Don't go in.");

    void ScatterNotes()
    {
        RegisterPinned();
        const float K = Units.BlitzToMeters;
        var home = Root.GlobalPosition;
        var spots = A.InGrid
            ? Facility.Waypoints.Select(b => new Vector3(b.X * K, b.Y * K, -b.Z * K)).Where(p => p.DistanceTo(home) is > 10 and < 70).OrderBy(_ => Rng.Next()).ToList()
            : Enumerable.Range(0, Negations.Length).Select(i => W(new Vector3(-3.4f + i * 0.6f, 0.2f, -2.0f))).ToList();
        var used = new List<Vector3>();
        for (int i = 0; i < Negations.Length; i++)
        {
            var p = spots.FirstOrDefault(s => used.All(u => u.DistanceTo(s) > 8));
            if (p == default) p = spots.Count > i ? spots[i] : W(new Vector3(0, 0.2f, -2));
            used.Add(p);
            string name = $"Staff Note on SCP-055 ({i + 1}/{Negations.Length})";
            AnnexItems.Doc(name, $"STAFF NOTE - SCP-055\n\nWhat we know:\n\n{Negations[i]}\n\nThat's all. Everyone who has been in has written one of these. Nobody remembers writing theirs. Keep them.");
            var b = ToBlitz(p + Vector3.Up * 0.3f);
            _notes.Add(Facility.SpawnItem(name, "adoc", b.X, b.Y, b.Z));
        }
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        // the door on its bearings: it swings shut on its own unless something holds it
        if (Entrance != null)
        {
            if (_wedged) Entrance.Open = true;
            else if (Entrance.Open && (_closeT += ft) > 70 * 2.5f) { Entrance.Open = false; _closeT = 0; }
            if (!Entrance.Open) _closeT = 0;
        }
        if (_cutting) { Cut(ft); return; }
        var p = PlayerLocal;
        if (Player.KillTimer >= 0 && p.Z > Threshold && InsideLocal(p))
        {
            _insideT += ft;
            // wedged: you get a moment longer each visit; otherwise it's over at once
            if (!_wedged || _insideT > 70 * Mathf.Min(3, 0.5f + _fragments * 0.5f)) StartCut();
        }
        else _insideT = 0;
        if (!_notesDone && _notes.Count > 0 && (_notesCheckT -= ft) <= 0) { _notesCheckT = 35; if (AllNotesPicked()) NotesDone(); }
    }

    float _notesCheckT;
    /// <summary>Every note picked up, by name, wherever it is now. A load replaces the item nodes (the ones spawned here are
    /// freed), so a freed node no longer counts as picked (user 2026-12-17: the achievement came on a reload, notes uncollected).</summary>
    bool AllNotesPicked()
    {
        for (int i = 0; i < Negations.Length; i++)
        {
            string name = $"Staff Note on SCP-055 ({i + 1}/{Negations.Length})";
            if (!Facility.Items.Any(n => GodotObject.IsInstanceValid(n) && n.Data.Picked && n.Data.Name == name)) return false;
        }
        return true;
    }

    void StartCut()
    {
        _cutting = true; _cutT = 0;
        A.Ui.Fade = 1;
        _visits++;
        int lost = Rand(17, 41);
        _minutesLost += lost;
        Player.Sanity -= 150 + _visits * 60;
        // back out in the corridor, facing away, the door shutting
        Player.Teleport(W(new Vector3(Rnd(-0.8f, 0.8f), 0, -1.6f)), Mathf.DegToRad(RootYawDeg) + Rnd(-0.6f, 0.6f));   // facing out, away from the door
        _wedgeLost = _wedged && Rng.Next(2) == 0;
        if (_wedgeLost) _wedged = false;
        if (Entrance != null && !_wedged) Entrance.Open = false;
        // something from inside, that you don't remember taking
        var (name, temp) = Keepsakes[Rng.Next(Keepsakes.Length)];
        var it = Item(name, temp, PlayerLocal + Vector3.Up);
        Inv.PickItem(it);
        _keep = name;
        // the document goes blank
        AnnexItems.DocText["Document SCP-055"] = "Item #: SCP-055\n\nObject Class: Keter\n\n(The rest of the page is blank. You are fairly sure it wasn't.)";
        if (Log) GD.Print($"[055] visit {_visits}: cut, {lost} min lost, kept {name}, wedged {_wedged}");
        _lost = lost;
    }
    int _lost;
    string _keep = "";
    bool _wedgeLost;

    void Cut(float ft)
    {
        _cutT += ft;
        A.Ui.Fade = Mathf.Max(0, 1 - Mathf.Max(0, _cutT - 70 * 0.6f) / (70 * 1.4f));
        if (_cutT < 70 * 2) return;
        _cutting = false; A.Ui.Fade = 0;
        string msg = $"You're standing in the corridor. The heavy door is swinging shut. Your watch says {_lost} minutes have passed. There's a {_keep} in your hand you don't remember picking up.";
        if (_insideT > 70 * 0.4f && _fragments < Fragments.Length) { msg += "\n" + Fragments[_fragments]; _fragments++; }
        if (_wedgeLost) msg += "\nThe wedge is gone. You didn't take it out. Did you?";
        Say(msg, 9);
        _insideT = 0;
    }

    void NotesDone()
    {
        _notesDone = true;
        Achievements.Give(Achievements.Negations055);
        RegisterPinned();
        Item("SCP-055: What It Is Not (pinned)", "adoc", new Vector3(-1.4f, 1.05f, -0.12f));
        Say("Six notes, six things it isn't. Laid side by side they make a shape - the shape of a gap.", 5);
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "wedge055") return false;
        if (Entrance == null || PlayerLocal.DistanceTo(Vector3.Zero) > 2.5f) { Say("A rubber door wedge. Somewhere there's a door that needs one.", 3); return true; }
        if (!Entrance.Open) { Say("Open the door first, then wedge it.", 3); return true; }
        Inv.RemoveItem(item);
        _wedged = true;
        Say("You kick the wedge in under the door. It holds - for now.", 4);
        return true;
    }

    public override string Describe() => $"visits {_visits} fragments {_fragments} lost {_minutesLost}min wedged {_wedged} notes {_notes.Count(n => GodotObject.IsInstanceValid(n) && n.Data.Picked)}/{_notes.Count}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "enter": if (Entrance != null) Entrance.Open = true; Player.Teleport(W(new Vector3(0, 0, 2.5f)), 0); break;
            case "wedge": if (Entrance != null) Entrance.Open = true; _wedged = true; Player.Teleport(W(new Vector3(0, 0, 2.5f)), 0); break;
            case "notes": foreach (var n in _notes) if (GodotObject.IsInstanceValid(n)) Inv.PickItem(n); break;
        }
    }

    const string DocText = @"Item #: SCP-055

Object Class: Keter

Special Containment Procedures: SCP-055 is kept in a 5 x 5 x 2.5 m cement room with 50 cm walls inside a Faraday cage. The 2 x 2.5 m door is mounted on bearings and closes and locks automatically unless held open. No guards are to be posted outside. Staff working with other SCPs nearby should, where practical, stay at least 50 m from the room's centre.

Description: SCP-055 is an 'anti-meme'. Its appearance, its origin and its purpose are self-classifying: information about it does not stay. Observers can, however, remember what it is NOT. Staff are asked to write down anything they find they know about it, in those terms.

See Document 055-1, 055-2 (Dr. Marachek, Survey Team #19-055-127BXE). Recommendation: post at least one person who can remember SCP-055 at every critical site.";
}
