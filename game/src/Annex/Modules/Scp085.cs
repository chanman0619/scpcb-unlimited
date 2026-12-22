using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-085 "Cassy" (FritzWillie). Safe; her contact staff are Level 2: Light Containment, Level 2. A hand-drawn girl who
/// lives on paper. Her art studio: an easel with her 1964 Mustang drawing, art-supply shelves, the paper incinerator,
/// the "NO PAPER LEAVES THIS ROOM" search booth inside the door, wall O2 masks and the CO2 flood vents.
/// User-approved card 2026-12-17: her drawing pad is a carryable item. With the pad in the inventory she hops onto any
/// paper document being read and annotates it - circling a keypad code written on it, warning about the SCP a document
/// describes, mentioning SCPs she has "seen" on the other papers you carry. She knows only what is on paper. She must
/// NOT touch the S-NAV (user 2026-12-17). She gets lonely: writing to her (use the pad) keeps her chatty; ignored long
/// she sits with her back turned and writes little or nothing. Burnt in the incinerator, put through SCP-914, or
/// carried together with SCP-033's sheet, she is gone for good (the pad comes back blank). Walking out through the
/// search booth with the pad trips its alarm - a buzzer, the lamp, guards on you - while the security systems are up
/// (CB's remote door control; switch it off and the booth is dead).
/// </summary>
public sealed partial class Scp085 : AnnexModule
{
    public override string Number => "085";
    public override string Title => "\"Cassy\"";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 10f;
    public override float Depth => 10f;
    public override int EntranceKey => 2;

    const float H = 3.0f, BoothZ = 1.5f;
    static readonly Vector3 IncinAt = new(4.55f, 0, 7.4f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    bool _gone;
    float _lonely, _alarmT, _lastZ = 99, _scribbleT;
    bool _deadBoothSaid;
    Node3D _booth = null!, _incin = null!;
    MeshInstance3D? _lamp, _glow;
    readonly Dictionary<string, List<Note>> _notes = new();
    readonly HashSet<string> _mentioned = new();
    static Texture2D? _fig, _figSad;

    public override string[] Afflictions => new[] { nameof(_gone), nameof(_lonely) };
    public override string[] PerPlayer => System.Array.Empty<string>();   // the pad's own state, not a player's

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.75f, 0, 5.6f), new Vector3(-2.3f, 1.2f, 6.8f));

    record struct Note(string Text, bool Circle, string Code);

    public override void Build()
    {
        float hw = Width / 2;
        _gone = false; _lonely = 0; _alarmT = 0; _lastZ = 99; _notes.Clear(); _mentioned.Clear(); _deadBoothSaid = false;
        Shell(AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.2f, 3.0f), new Color(1f, 0.98f, 0.92f), 0.8f, 8);
        Kit.Light(new Vector3(-1.5f, H - 0.2f, 7.0f), new Color(1f, 0.98f, 0.92f), 0.8f, 8);
        Kit.Light(new Vector3(3.0f, H - 0.2f, 7.5f), new Color(1f, 0.95f, 0.88f), 0.6f, 6);

        // the search booth just inside the door
        _booth = Model("booth085", new Vector3(0, 0, BoothZ), 0, true);
        _lamp = _booth.FindChild("Lamp", true, false) as MeshInstance3D;
        if (_lamp != null) _lamp.MaterialOverride = AnnexMesh.Solid(new Color(0.5f, 0.05f, 0.05f), 0.3f, 0, 0.2f);
        // the screen wall across the room either side of it (user 2026-12-17: you could walk round the booth): the booth
        // is the only way in or out, wired-glass windows above waist height so the room still reads from the door
        Partition(new Vector3(-hw, 0, BoothZ), new Vector3(hw, 0, BoothZ), H, AnnexKit.Mat("whitewall.jpg"),
            new AnnexKit.Hole(1.0f, 2.8f, 1.0f, 2.2f, true),
            new AnnexKit.Hole(hw - 0.75f, 1.5f, 0, 2.31f),          // the booth (its posts and top bar hide the edges)
            new AnnexKit.Hole(hw + 1.2f, 2.8f, 1.0f, 2.2f, true));
        WallMount(Kit.Plate("NO PAPER LEAVES THIS ROOM\nALL STAFF ARE SEARCHED", new Vector3(-hw + 0.004f, 2.0f, 0.85f), 90, 0.85f, AnnexPlates.Style.Danger), "085 booth");
        WallMount(Kit.Plate("SCP-085 ART STUDIO\nPAPER IS INVENTORIED\nIN AND OUT", new Vector3(hw - 0.004f, 2.0f, 0.85f), 270, 0.75f, AnnexPlates.Style.Steel), "085 studio");

        // her corner: the easel with the Mustang, a table with the pad, the supply shelves
        var easel = Model("easel085", new Vector3(-2.3f, 0, 6.9f), 20, true);
        // the label photo shows Cassy herself (the SCP): beside her Mustang on the easel's drawing
        if (Annex.PhotoMode && easel.FindChild("Canvas", true, false) is MeshInstance3D cv && cv.MaterialOverride is StandardMaterial3D cm)
        { var m2 = (StandardMaterial3D)cm.Duplicate(); m2.AlbedoTexture = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath("mustang085_cassy.png")); cv.MaterialOverride = m2; }
        Model("shelf085", new Vector3(-hw + 0.21f, 0, 3.6f), -90, true);
        Model("shelf085", new Vector3(-hw + 0.21f, 0, 5.0f), -90, true);
        Model("desk", new Vector3(0.8f, 0, 6.2f), 0, true);
        Model("chair048", new Vector3(0.8f, 0, 5.5f), 180, true);   // on the drawers' side, facing the desk (user 2026-12-17)
        Doc("Document SCP-085", DocText, new Vector3(0.3f, 0.79f, 6.2f));
        Item("Cassy's Drawing Pad", "pad085", new Vector3(1.2f, 0.79f, 6.15f));
        WallMount(Kit.Plate("WRITE TO HER DAILY\nSHE GETS LONELY", new Vector3(-1.0f, 1.9f, Depth - 0.004f), 180, 0.6f, AnnexPlates.Style.White), "085 lonely");

        // the incinerator and its warning
        _incin = Model("incin085", IncinAt, 90, true);
        _glow = _incin.FindChild("Glow", true, false) as MeshInstance3D;
        if (_glow != null) _glow.MaterialOverride = AnnexMesh.Solid(new Color(1f, 0.45f, 0.1f), 0.4f, 0, 0.4f);
        WallMount(Kit.Plate("PAPER INCINERATOR\nALL SKETCHES AT SHIFT END\nNEVER THE PAD", new Vector3(hw - 0.004f, 1.85f, IncinAt.Z - 1.0f), 270, 0.7f, AnnexPlates.Style.Caution), "085 incinerator");
        Click(IncinAt + new Vector3(-0.4f, 0.9f, 0), 1.6f, Incinerate);

        // fire safety: O2 masks on both side walls, CO2 flood vents up high
        Model("o2panel085", new Vector3(-hw + 0.102f, 1.65f, 7.6f), -90, false);
        Model("o2panel085", new Vector3(hw - 0.102f, 1.65f, 4.6f), 90, false);
        var grille = AnnexMesh.Solid(new Color(0.25f, 0.26f, 0.27f), 0.6f, 0.4f);
        foreach (float x in new[] { -2.5f, 2.5f }) Kit.Box(new Vector3(x, H - 0.35f, Depth - 0.012f), new Vector3(0.7f, 0.25f, 0.02f), grille, 1f, false);
        WallMount(Kit.Plate("CO2 FLOOD SYSTEM\nON ALARM: MASK ON, GET OUT", new Vector3(0, H - 0.75f, Depth - 0.004f), 180, 0.75f, AnnexPlates.Style.Danger), "085 co2");

        ScpcbD.Game.InventoryUi.PaperOverlay = Overlay;
        ScpcbD.Game.Events.EventSystem.Annex914 = (it, setting) =>
        {
            if (it.Data.TempName != "pad085" || _gone) return false;
            Gone("SCP-914");
            return true;
        };
    }

    ItemNode? Pad => Inv.Slots.FirstOrDefault(i => i != null && GodotObject.IsInstanceValid(i) && i.Data.TempName == "pad085");
    bool WithYou => !_gone && Pad != null;

    void Gone(string how)
    {
        if (_gone) return;
        _gone = true;
        foreach (var it in Inv.Slots) if (it != null && it.Data.TempName == "pad085") it.Data.Name = "Blank Drawing Pad";
        _notes.Clear();
        if (Log) GD.Print($"[085] gone: {how}");
    }

    // ------------------------------------------------------------------ the incinerator

    void Incinerate()
    {
        var held = Inv.SelectedItem;
        if (held == null || held.Data.TempName is not ("pad085" or "paper" or "adoc" or "scp033"))
        {
            Say("A steel hatch, warm to the touch. Inside, a bed of embers. Papers go in here.", 3);
            return;
        }
        if (held.Data.TempName == "pad085" && !_gone)
        {
            A.Ui.ShowDialog("Paper Incinerator", "You hold the drawing pad over the hatch. On the top sheet a little pencil girl has stopped moving. She is looking up at you.", new[] { "Burn it.", "Don't." }, k =>
            {
                A.Ui.CloseDialog();
                if (k != 0) { Say("You put the pad down. The girl on the page lets out a long breath you can almost hear.", 3); return; }
                Burn(held);
                Gone("burnt");
                Say("The pad curls up in the flames. For a moment every page shows the same drawing - a girl waving - then it is ash.", 5);
            });
            return;
        }
        Burn(held);
        Say($"The {held.Data.Name} curls up in the flames and is gone.", 3);
    }

    void Burn(ItemNode item)
    {
        Inv.SelectedItem = null;
        Inv.RemoveItem(item);
        Sound(AnnexMesh.AssetPath("incin085.wav"), IncinAt + new Vector3(-0.4f, 0.6f, 0), 6, 0.8f);
        if (_glow?.MaterialOverride is StandardMaterial3D g) g.EmissionEnergyMultiplier = 3f;
    }

    // ------------------------------------------------------------------ the pad

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "pad085") return false;
        Inv.SelectedItem = null;
        if (_gone) { Say("The pad is blank. Every page. Whoever was here is gone.", 4); return true; }
        Chat();
        return true;
    }

    void Chat()
    {
        bool sad = _lonely > 75;
        string open = sad
            ? "On the top sheet a little pencil girl sits with her back to you. When you write \"hello\" she takes a long time to turn round."
            : "A little pencil girl skips across the top sheet and waves. In round, careful letters she writes: HI!! I'M CASSY.";
        var opts = new[] { "Hi Cassy!", "Draw me something.", "What do my papers say?", "Thanks for the help.", "Put the pad away." };
        A.Ui.ShowDialog("Cassy's Drawing Pad", open, opts, k =>
        {
            Sfx.Play2D(A, AnnexMesh.AssetPath("scribble085.wav"), 0.7f);
            switch (k)
            {
                case 0:
                    _lonely = Mathf.Max(0, _lonely - 50);
                    A.Ui.ShowDialog("Cassy", sad ? "...hi. i thought you forgot about me." : "HI!!! it's so quiet on paper. show me more papers, i'll read them for you!", new[] { "Back" }, _ => Chat());
                    break;
                case 1:
                    _lonely = Mathf.Max(0, _lonely - 30);
                    A.Ui.ShowDialog("Cassy", Pick("She draws a red car with a stripe down the side - a 1964 Mustang - and herself at the wheel. MINE ONE DAY!!", "She draws you, with a big smile. Then she draws herself holding your hand, and colours it in.", "She draws a house with a garden and a dog. Then she rubs out the dog. \"I always wanted one.\""), new[] { "Back" }, _ => Chat());
                    break;
                case 2:
                    _lonely = Mathf.Max(0, _lonely - 10);
                    A.Ui.ShowDialog("Cassy", Summary(), new[] { "Back" }, _ => Chat());
                    break;
                case 3:
                    _lonely = Mathf.Max(0, _lonely - 40);
                    A.Ui.ShowDialog("Cassy", "She goes pink - you can tell because she scribbles her cheeks in. \"you're welcome!! that's what friends are for.\"", new[] { "Back" }, _ => Chat());
                    break;
                default: A.Ui.CloseDialog(); break;
            }
        });
    }

    static string Pick(params string[] s) => s[Rng.Next(s.Length)];

    /// <summary>What she has read on the papers you carry, as she'd write it out.</summary>
    string Summary()
    {
        var lines = new List<string>();
        foreach (var it in Papers())
            foreach (var n in NotesFor(it.Data.Name, TextOf(it)))
                if (!n.Text.StartsWith("I saw") && lines.Count < 6) lines.Add($"{it.Data.Name}: {(n.Code != "" ? "the code is " + n.Code : n.Text)}");
        return lines.Count == 0 ? "\"you don't have any papers!! i can only see what's on paper.\"" : "She writes a list in the margin:\n" + string.Join("\n", lines.Distinct());
    }

    IEnumerable<ItemNode> Papers() => Inv.Slots.Where(i => i != null && GodotObject.IsInstanceValid(i) && i.Data.TempName is "paper" or "adoc" or "oldpaper")!;

    static string TextOf(ItemNode it) => it.Data.TempName == "adoc" && AnnexItems.DocText.TryGetValue(it.Data.Name, out var t) ? t : "";

    // ------------------------------------------------------------------ her notes

    static readonly Dictionary<string, string> CbWarnings = new()
    {
        ["173"] = "DON'T BLINK when it's there!! keep looking at it", ["106"] = "the old man goes through walls. RUN!!",
        ["096"] = "DON'T look at his face!!!", ["049"] = "the bird-mask doctor - don't let him touch you",
        ["008"] = "zombie stuff!! wear the yellow suit", ["012"] = "don't read the music. it makes people hurt themselves",
        ["035"] = "the mask tells lies. don't put it on", ["079"] = "the old computer opens and shuts doors. it's watching",
        ["682"] = "the big lizard can't die. stay far away", ["372"] = "something fast at the edge of your eyes",
        ["500"] = "the red pills make you better!", ["714"] = "the ring makes you sleepy but safe from some things",
        ["513"] = "don't ring the bell!!", ["860"] = "the blue key opens a door to a forest. something lives there",
        ["895"] = "don't look at the cameras by the coffin", ["939"] = "they copy voices. stay quiet",
        ["966"] = "you can't see them without the night goggles", ["970"] = "the hallway goes round and round",
        ["1048"] = "the teddy bear makes copies of itself...", ["1123"] = "the skull shows you bad memories",
        ["1162"] = "the hole in the wall takes something and gives something", ["1499"] = "the gas mask takes you somewhere else",
        ["427"] = "the locket heals you but don't wear it too long", ["093"] = "the red disc and the mirror...",
    };
    static readonly Regex NumRe = new(@"SCP-(\d{3,4})", RegexOptions.Compiled);
    static readonly Regex CodeRe = new(@"(?i)(code|combination|keypad|password|pin)\b[^0-9\n]{0,40}(\d{4})\b", RegexOptions.Compiled);
    static readonly Regex RuleRe = new(@"[^.\n]*\b([Nn]o|not|never|must|only)\b[^.\n]*\.", RegexOptions.Compiled);

    List<Note> NotesFor(string name, string text)
    {
        string key = name + "\u0001" + text.Length;
        if (_notes.TryGetValue(key, out var have)) return have;
        var l = new List<Note>();
        // a code written on the paper: she circles it
        if (name.Contains("Burnt Note") && name.StartsWith("Burnt") && ScpcbD.Game.KeypadUi.AccessCode is { Length: 4 } ac)
            l.Add(new Note("the number on the burnt bit!", true, ac));
        else if (CodeRe.Match(text) is { Success: true } cm)
            l.Add(new Note($"a code!! {cm.Groups[2].Value}", true, cm.Groups[2].Value));
        // the SCP it describes
        var nm = NumRe.Match(name);
        if (nm.Success)
        {
            var num = nm.Groups[1].Value;
            if (Lines.TryGetValue(num, out var own) && name.StartsWith("Document")) l.Add(new Note(own, false, ""));
            else if (CbWarnings.TryGetValue(num, out var w) && name.StartsWith("Document")) l.Add(new Note(w, false, ""));
            else if (!name.StartsWith("Document")) l.Add(new Note(RemarkFor(name), false, ""));   // an addendum, a log, a report about it
            else if (text != "")
            {
                string cls = Regex.Match(text, @"Object Class:\s*(\w+)") is { Success: true } c ? c.Groups[1].Value : "";
                l.Add(new Note(cls switch { "Keter" => "KETER means REALLY dangerous. be careful!!", "Euclid" => "euclid = be careful with this one", "Safe" => "this one's safe i think :)", _ => "i don't know this word..." }, false, ""));
                var proc = text.Contains("Special Containment Procedures:") ? text[(text.IndexOf("Special Containment Procedures:") + 31)..] : text;
                if (RuleRe.Match(proc) is { Success: true } rm)
                {
                    var s = rm.Value.Trim();
                    if (s.Length > 70) s = s[..67] + "...";
                    l.Add(new Note("remember: " + s.ToLowerInvariant(), false, ""));
                }
            }
        }
        else l.Add(new Note(RemarkFor(name), false, ""));   // a paper about no SCP: a remark of her own
        // what she's seen on the other papers you carry
        foreach (var other in Papers())
        {
            if (other.Data.Name == name) continue;
            // each other paper's SCP once, on one page only (user 2026-12-17: the 173 line was on every document)
            if (NumRe.Match(other.Data.Name) is { Success: true } om && CbWarnings.TryGetValue(om.Groups[1].Value, out var ow) && !l.Any(n => n.Text.StartsWith("I saw"))
                && !NumRe.Match(name).Value.EndsWith(om.Groups[1].Value) && _mentioned.Add(om.Groups[1].Value))
                l.Add(new Note($"I saw SCP-{om.Groups[1].Value} on your other paper - {ow}", false, ""));
        }
        return _notes[key] = l;
    }

    /// <summary>Drawn over the page being read: her figure in the corner and her notes in pencil.</summary>
    void Overlay(CanvasItem c, Rect2 r, string name, string text)
    {
        if (!WithYou || Annex.Current?.Modules.Contains(this) != true) return;
        _fig ??= ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath("cassy085.png"));
        _figSad ??= ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath("cassy085_sad.png"));
        var font = AnnexDocs.Journal;
        float u = r.Size.X / 581f;
        var pencil = new Color(0.1f, 0.1f, 0.16f, 1f);   // darker (user 2026-12-17: hard to read over the print)
        bool sad = _lonely > 75;
        float bob = Mathf.Sin(Time.GetTicksMsec() / 260f) * 3 * u;
        var fsz = new Vector2(78, 117) * u;
        var fpos = r.Position + r.Size - fsz - new Vector2(14, 10) * u + new Vector2(0, sad ? 0 : bob);
        if ((sad ? _figSad : _fig) is { } tex) c.DrawTextureRect(tex, new Rect2(fpos, fsz), false, new Color(1, 1, 1, 0.95f));
        if (sad) return;   // ignored too long: she won't write
        // her sketch of what the paper is about (or a doodle), drawn above her, a little crooked
        if (SketchFor(name) is { } sk)
        {
            var ssz = new Vector2(150, 150) * u;
            var spos = r.Position + new Vector2(r.Size.X - ssz.X - 22 * u, r.Size.Y - fsz.Y - ssz.Y - 18 * u);
            c.DrawSetTransform(spos + ssz / 2, Mathf.DegToRad(-4f), Vector2.One);
            c.DrawTextureRect(sk, new Rect2(-ssz / 2, ssz), false, new Color(1, 1, 1, 0.9f));
            c.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }
        var notes = NotesFor(name, text);
        int max = _lonely > 40 ? 1 : 3;
        // her notes stack upward from just above the page footer (SCP documents print CONFIDENTIAL there), wrapped to
        // the space left of her figure
        float maxW = r.Size.X - fsz.X - 60 * u;
        float y = r.Position.Y + r.Size.Y * 0.885f;
        int px = Mathf.Max(12, (int)(27 * u));
        foreach (var n in notes.Take(max))
        {
            var sz = font.GetMultilineStringSize(n.Text, HorizontalAlignment.Left, maxW, px);
            y -= sz.Y + 6 * u;
            c.DrawSetTransform(new Vector2(r.Position.X + 28 * u, y), Mathf.DegToRad(-1.5f), Vector2.One);
            // a pale smudge under her writing (she rubs the print out first), then the pencil with a light halo
            c.DrawRect(new Rect2(new Vector2(-8 * u, -2 * u), sz + new Vector2(16 * u, 8 * u)), new Color(0.97f, 0.96f, 0.92f, 0.88f));
            c.DrawMultilineStringOutline(font, new Vector2(0, px), n.Text, HorizontalAlignment.Left, maxW, px, -1, Mathf.Max(2, (int)(4 * u)), new Color(0.97f, 0.96f, 0.92f, 0.9f));
            c.DrawMultilineString(font, new Vector2(0, px), n.Text, HorizontalAlignment.Left, maxW, px, -1, pencil);
            c.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            if (n.Circle)
            {
                // the code itself, big in the top-right margin, ringed twice by hand
                var cp = r.Position + new Vector2(r.Size.X - 110 * u, 190 * u);
                var csz = font.GetStringSize(n.Code, HorizontalAlignment.Left, -1, (int)(40 * u));
                c.DrawString(font, cp + new Vector2(-csz.X / 2, 14 * u), n.Code, HorizontalAlignment.Left, -1, (int)(40 * u), new Color(0.75f, 0.1f, 0.1f, 0.95f));
                for (int k = 0; k < 2; k++)
                {
                    var pts = new Vector2[33];
                    for (int i = 0; i <= 32; i++)
                    {
                        float ang = i / 32f * Mathf.Tau + k * 0.3f;
                        pts[i] = cp + new Vector2(Mathf.Cos(ang) * (64 + k * 4), Mathf.Sin(ang) * (32 + k * 3)) * u;
                    }
                    c.DrawPolyline(pts, new Color(0.75f, 0.1f, 0.1f, 0.9f), 2.5f * u, true);
                }
            }
        }
        if ((_scribbleT -= 1) <= 0) { _scribbleT = 60 * 30; Sfx.Play2D(A, AnnexMesh.AssetPath("scribble085.wav"), 0.5f); }
    }

    // ------------------------------------------------------------------ the tick

    public override void Tick(float ft)
    {
        if (_glow?.MaterialOverride is StandardMaterial3D g && g.EmissionEnergyMultiplier > 0.4f) g.EmissionEnergyMultiplier = Mathf.Max(0.4f, g.EmissionEnergyMultiplier - 0.01f * ft);
        if (_gone) { if (Pad is { } p && p.Data.Name != "Blank Drawing Pad") p.Data.Name = "Blank Drawing Pad"; }
        else if (Pad != null)
        {
            _lonely = Mathf.Min(100, _lonely + ft / 70f / 15f);   // +1 every 15 s: ~25 minutes ignored and she gives up
            // SCP-033's sheet in the same pockets: the paper that eats meaning eats her
            if (Inv.Slots.Any(i => i != null && i.Data.TempName == "scp033"))
            {
                Gone("SCP-033");
                Say("Something is wrong with the drawing pad. The pencil girl is running across the pages, and the lines behind her are coming undone. Then there is nothing on any page at all.", 6);
            }
        }
        TestWalkOut();
        Booth(ft);
    }

    void Booth(float ft)
    {
        if (_alarmT > 0)
        {
            _alarmT -= ft;
            if (_lamp?.MaterialOverride is StandardMaterial3D lm) lm.EmissionEnergyMultiplier = ((int)(_alarmT / 10) % 2 == 0) ? 4f : 0.2f;
            if (_alarmT <= 0 && _lamp?.MaterialOverride is StandardMaterial3D l2) l2.EmissionEnergyMultiplier = 0.2f;
        }
        if (!PlayerInside) { _lastZ = 99; return; }
        float z = PlayerLocal.Z;
        bool crossedOut = _lastZ > BoothZ && z <= BoothZ;   // anywhere across the room (the screen wall leaves only the booth)
        _lastZ = z;
        if (!crossedOut || Pad == null) return;
        if (!DoorNode.RemoteDoorOn)
        {
            if (!_deadBoothSaid) { _deadBoothSaid = true; Say("The search booth's lamp stays dark: the security systems are down.", 3); }
            return;
        }
        Alarm();
    }

    void Alarm()
    {
        _alarmT = 70 * 5;
        Sound(AnnexMesh.AssetPath("booth085.wav"), new Vector3(0, 2.3f, BoothZ), 25, 1f);
        Sound(AnnexMesh.AssetPath("booth085.wav"), new Vector3(0, 2.3f, BoothZ), 25, 1f);
        Say("The booth buzzes and its lamp flashes red. A recorded voice: \"PAPER DETECTED. REMAIN WHERE YOU ARE.\"", 5);
        ScpcbD.World.Npcs.NpcHuman.Noise(W(new Vector3(0, 1, BoothZ)), 40);
        ScpcbD.World.Npcs.NpcHuman.PlayerHostile = Mathf.Max(ScpcbD.World.Npcs.NpcHuman.PlayerHostile, 70 * 30);
        if (Log) GD.Print("[085] booth alarm");
    }

    public override string Describe() => $"{(_gone ? "GONE" : Pad != null ? "carried" : "in room")} lonely {_lonely:0} alarm {_alarmT / 70:0.0}s remote {DoorNode.RemoteDoorOn}";

    public override void Test(string arg)
    {
        var pad = A.Inventory.Slots.FirstOrDefault(i => i?.Data.TempName == "pad085");
        ItemNode Give(string name, string temp)
        {
            var it = Item(name, temp, PlayerLocal + Vector3.Up * 0.5f);
            Inv.PickItem(it);
            return it;
        }
        switch (arg)
        {
            case "take": if (pad == null) Give("Cassy's Drawing Pad", "pad085"); break;
            case "notes":   // the pad, a CB SCP doc, an annex doc with a code: print her notes and show one page
                if (pad == null) Give("Cassy's Drawing Pad", "pad085");
                Give("Document SCP-173", "paper");
                AnnexItems.Doc("Maintenance memo 085-test", "Maintenance memo\nThe storeroom keypad code has been changed to 4482. Do not write it down.");
                Give("Maintenance memo 085-test", "adoc");
                foreach (var p in Papers()) GD.Print($"[085] notes on {p.Data.Name}: {string.Join(" | ", NotesFor(p.Data.Name, TextOf(p)).Select(n => n.Text + (n.Code != "" ? $" [{n.Code}]" : "")))}");
                foreach (var p in Papers()) GD.Print($"[085] notes on Document SCP-085: {string.Join(" | ", NotesFor("Document SCP-085", DocText).Select(n => n.Text))}");
                A.Ui.ShowDocument("Maintenance memo 085-test", AnnexItems.DocText["Maintenance memo 085-test"]);
                break;
            case "doc053":   // an annex SCP's document with her line and sketch on it
                if (pad == null) Give("Cassy's Drawing Pad", "pad085");
                Give("Document SCP-173", "paper");
                if (AnnexItems.DocText.TryGetValue("Document SCP-053", out var d53)) A.Ui.ShowDocument("Document SCP-053", d53);
                break;
            case "page173":
                if (pad == null) Give("Cassy's Drawing Pad", "pad085");
                Inv.SelectedItem = Give("Document SCP-173", "paper");
                break;
            case "lonely": if (pad == null) Give("Cassy's Drawing Pad", "pad085"); _lonely = 90; A.Ui.ShowDocument("Document SCP-085", DocText); break;
            case "booth":
                if (pad == null) Give("Cassy's Drawing Pad", "pad085");
                Player.Teleport(W(new Vector3(0, 1.4f, BoothZ + 0.8f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi);
                _testWalkOut = true;
                break;
            case "033": if (pad == null) Give("Cassy's Drawing Pad", "pad085"); Give("SCP-033", "scp033"); break;
            case "burn":
                Inv.SelectedItem = pad ?? Give("Cassy's Drawing Pad", "pad085");
                Burn(Inv.SelectedItem!); Gone("burnt (test)");
                break;
            case "chat": if (pad == null) Give("Cassy's Drawing Pad", "pad085"); Chat(); break;
        }
        GD.Print($"[085] test {arg}: {Describe()}");
    }
    bool _testWalkOut;

    void TestWalkOut()
    {
        if (!_testWalkOut) return;
        // walk the player out through the booth: half a metre a tick toward the door
        var to = W(new Vector3(0, 0, 0.6f));
        var p = Player.GlobalPosition;
        if (L(p).Z <= 0.7f) { _testWalkOut = false; return; }
        Player.Teleport(p.MoveToward(to with { Y = p.Y }, 0.05f), Player.Rotation.Y);
    }

    const string DocText = @"Item #: SCP-085

Object Class: Safe

Special Containment Procedures: SCP-085 is kept on a drawing pad in a standard art studio. No paper is to leave the studio without inspection at the search booth. The studio is fitted with a CO2 flood system and wall O2 masks; open flame is prohibited except in the paper incinerator. Level 2 personnel assigned to SCP-085 are to write to it daily: SCP-085 becomes withdrawn and uncooperative when ignored.

Description: SCP-085, who calls herself ""Cassy"", is a hand-drawn human female, approximately 5 cm tall, drawn in graphite pencil. SCP-085 is capable of moving between any drawn or printed images on contiguous paper, and of reading and writing. She appears to be a girl in her early twenties and is friendly, curious and talkative.

SCP-085 can interact with other drawings on paper as if they were real objects. She cannot leave paper. Damage to the paper she is on is harmful to her.

Addendum: SCP-085 has expressed a wish to own a 1964 Ford Mustang, and has drawn it many times.";
}
