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
/// SCP-152 "Book of Endings" (MalcolmMacLean). User-approved card 2026-12-22. LCZ Level 2, the reading room. The last page is about you: how
/// you died the last time, if this run was loaded again after a death, and otherwise how you very nearly did. Every entry says which small
/// thing would have made the difference, and what's loose on this map that will be next. When there's a new entry the book is gone for one
/// second. The printer copies pages; the death screen quotes what the book had to say.
/// </summary>
public sealed class Scp152 : AnnexModule
{
    public override string Number => "152";
    public override string Title => "Book of Endings";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 6.4f;
    public override float Depth => 7.4f;
    public override int EntranceKey => 2;   // "off-limits to personnel below clearance level 2"

    const float H = 2.8f; const int Pages = 6; static readonly Vector3 Desk = new(0.2f, 0, 4.9f), Copier = new(2.6f, 0, 6.6f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0; static Scp152? _me;
    sealed class Entry { public string Scp = "", How = "", Room = "", When = ""; public bool Dead; }
    readonly List<Entry> _log = new(); float _t, _gone = -1, _watch, _quiet; bool _low; int _printed; Node3D _book = null!, _pages = null!; Entry? _last;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.2f, 0.12f, 3.95f), new Vector3(0.2f, 0.82f, 4.9f));
    public override float? PhotoFov => 40;
    public static void RegisterItems() { for (int i = 1; i <= Pages; i++) AnnexItems.Doc($"Page from SCP-152 ({i})", "The sheet came out of the printer blank."); }

    public override void Build()
    {
        _me = this; float hw = Width / 2; Shell(AnnexKit.Mat("carpet.jpg", new Color(0.36f, 0.4f, 0.46f)), AnnexKit.Mat("whitewall.jpg", new Color(0.62f, 0.62f, 0.58f)), AnnexKit.Mat("ceiling.jpg"), H);
        NoShadow(Model("lamp152", new Vector3(Desk.X, H, Desk.Z - 0.05f), 0)); Kit.Light(new Vector3(Desk.X, H - 0.92f, Desk.Z - 0.05f), new Color(1f, 0.84f, 0.58f), 2.7f, 7f, true, false);   // one ceiling lamp
        Model("desk", Desk, 0, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", Desk + new Vector3(0.05f, 0, -0.95f), 178, 1f, true); _book = Model("book152", Desk + new Vector3(0, 0.777f, -0.02f), 0); ClickBox(Desk + new Vector3(0, 0.84f, -0.02f), new Vector3(0.34f, 0.08f, 0.24f), 2f, Read);
        Model("printer152", Copier, 0, true); ClickBox(Copier + new Vector3(0, 0.8f, -0.2f), new Vector3(0.3f, 0.12f, 0.25f), 2f, Print); Model("desk", new Vector3(-hw + 0.55f, 0, 6.2f), -90, true); Turn(Doc("Document SCP-152", DocText, new Vector3(-hw + 0.72f, 0.79f, 6.6f)), 88); Turn(Doc("Incident Report 152-05", Incident, new Vector3(-hw + 0.45f, 0.79f, 6.35f)), 96); CamFeed(new Vector3(hw - 0.45f, H + CamFlush, 0.75f), 145, 28, 0, new Vector3(-hw + 0.38f, 0.78f, 5.8f), 90);
        WallMount(Kit.Plate("QUIET, PLEASE.\nSOMEBODY IS READING.", new Vector3(-1.75f, 1.7f, WallT + 0.004f), 0, 0.66f, AnnexPlates.Style.Steel), "152 quiet"); WallMount(Kit.Plate("LAST PAGE ONLY.\nDO NOT LOOK YOURSELF UP.", new Vector3(0.2f, 1.75f, Depth - 0.004f), 180, 0.8f, AnnexPlates.Style.Black), "152 last"); Model("bookcase", new Vector3(-1.7f, 0, Depth - 0.24f), 0, true); Model("stool132", new Vector3(-0.7f, 0, Depth - 0.36f), 0, true);
        // the last death of this run, kept beside the save: a page about it, once it's been loaded again
        if (!Annex.PhotoMode && GameSettings.Launch && GameSettings.LaunchLoad != "") ReadDeath(); else if (Array.IndexOf(CmdArgs.All, "--annex-test") < 0) ForgetDeath();
        var old = PlayerController.DeathFilter; PlayerController.DeathFilter = m => { var s = old?.Invoke(m) ?? m; return _me == this && Player != null && Players.FocusIsLocal ? Died(s) : s; };
    }

    // ---------------------------------------------------------------- what it knows

    static string DeathFile => "user://scp152_" + string.Concat((GameSettings.LaunchName + "_" + (ScpcbD.Game.GameRoot.LastSeed ?? "")).Select(c => char.IsLetterOrDigit(c) || c is '_' or '-' ? c : '_')) + ".txt";
    void ReadDeath() { if (!FileAccess.FileExists(DeathFile)) return; using var f = FileAccess.Open(DeathFile, FileAccess.ModeFlags.Read); if (f?.GetAsText().Split('\t') is { Length: >= 4 } p) { _last = new Entry { Scp = p[0], How = p[1], Room = p[2], When = p[3], Dead = true }; if (Log) GD.Print($"[152] last death: {p[0]} in {p[2]}"); } }
    static void ForgetDeath() { if (FileAccess.FileExists(DeathFile)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(DeathFile)); }
    string Died(string msg)
    {
        if (msg.Contains("SCP-152, last page:")) return msg; var e = new Entry { Scp = Cause(msg, 12), How = msg, Room = Where(Player), When = Clock(), Dead = true }; using (var f = FileAccess.Open(DeathFile, FileAccess.ModeFlags.Write)) f?.StoreString($"{e.Scp}\t{msg.Replace('\t', ' ').Replace("\n", " ")}\t{e.Room}\t{e.When}"); if (Log) GD.Print($"[152] died: {e.Scp} in {e.Room}"); return msg + "\n\nSCP-152, last page: \"" + Short(e) + "\"";
    }
    static string Where(PlayerController p) { var a = Annex.Current; var m = a?.Modules.FirstOrDefault(x => x.InsideLocal(x.L(p.GlobalPosition), 0.3f)); if (m != null) return "SCP-" + m.Number + "'s chamber"; return (a?.Facility.RoomAt(p.GlobalPosition)?.Zone ?? -1) switch { 0 => "Light Containment", 1 => "Heavy Containment", 2 => "the Entrance Zone", _ => "the halls" }; }
    static string Clock() { var s = (int)(Time.GetTicksMsec() / 1000) + 3 * 3600; return $"{s / 3600 % 24:00}:{s / 60 % 60:00}"; }
    /// <summary>The SCP it was: named in the text of the death, or the nearest thing loose, or none.</summary>
    string Cause(string msg, float near) { var m = System.Text.RegularExpressions.Regex.Match(msg, @"SCP-(\d{3,4})"); return m.Success ? m.Groups[1].Value : Nearest(Player.GlobalPosition, near) ?? ""; }
    static IEnumerable<(string n, Vector3 at)> Loose()
    {
        foreach (var t in NpcHuman.AnnexThreats) if (t.Hostile && t.IsActive && t.Label != "" && VisualStreamer.VisibleInTree(t.Node)) yield return (t.Label, t.Node.GlobalPosition); if (Annex.Current is not { } a) yield break;
        foreach (var par in new Node[] { a.Facility, a.Facility.GetParent() }) if (par != null) foreach (var c in ScpcbD.World.Npcs.ScpNodes.Under(par)) if (c is Node3D n && NpcHuman.ScpKind(n) is { Length: > 0 } k && n.IsInsideTree() && n.Visible) yield return (k, n.GlobalPosition);
    }
    static string? Nearest(Vector3 at, float max) { string? b = null; float d = max; foreach (var (n, p) in Loose()) { float q = p.DistanceTo(at); if (q < d && Mathf.Abs(p.Y - at.Y) < 5) { d = q; b = n; } } return b; }

    /// <summary>What would have been enough, and what the end looks like if it isn't. By SCP number.</summary>
    static readonly Dictionary<string, (string want, string end)> Want = new()
    {
        ["173"] = ("two people who had agreed out loud who would blink first", "It stood in every doorway in the world, and nobody could be found who hadn't looked away."), ["106"] = ("one person at the recall button, and forty seconds", "The floors went soft, first the cellars and then the rest. The last of them walked about in a corridor that wasn't there until his shoes gave out."),
        ["096"] = ("a paper bag", "The photograph had been on the front page. There was a queue."), ["049"] = ("a closed door and a little less conversation", "He cured them. He cured all of them. He was tired, and very moved, and there was nobody left to tell."), ["049-2"] = ("a room with one way in, and the patience to stand in it", "They got up again. Nobody had thought to ask what for."),
        ["939"] = ("walking instead of running", "The last voice on the radio was asking for help. It had been asking for eleven years. Nobody it belonged to was alive."), ["966"] = ("night vision goggles, and a battery that wasn't flat", "Nobody had slept. In the end it was hard to say on which day they'd stopped."), ["008"] = ("a lid put back on a box", "It took nineteen days. Eighteen of them were in the news."),
        ["035"] = ("not listening to a very good argument", "He had them all in stitches. Then he had the rest of them."), ["076"] = ("standing quite still, or being very interesting", "He looked for somebody worth his time. Then he looked again, more thoroughly."), ["682"] = ("another half-metre of acid", "It had said so. To be fair to it, it had said so every single time."), ["079"] = ("one hand on a plug", "The doors locked. All of them. It was not even angry."),
        ["017"] = ("a lamp, held low", "The Sun went down as usual."), ["149"] = ("a closed door and a tin of fly spray", "The sound came first. People thought it was the wires."), ["150"] = ("a mask", "They were stronger, and quicker, and nothing hurt. They were asked how they felt. They said they felt like themselves."), ["151"] = ("keeping one's eyes on one's shoes", "The museum was free on Sundays."), ["153"] = ("looking twice at the floor", "The cities stood for a long time. The plumbing was in perfect order."),
        ["140"] = ("a plaster on a cut finger", "It turned out that they had always been there. It said so in the book."), ["136"] = ("leaving the room before it laughed", "There was one for everybody."), ["121"] = ("not sitting down", "It ate the beds, and then it ate the hospitals."), ["054"] = ("a dry floor", "It rained. That was all. It rained for everybody."),
    };
    static string Wanted(string scp) => Want.TryGetValue(scp.Split('-')[0] == "049" && scp.Contains("-2") ? "049-2" : scp.Split('-')[0], out var w) ? w.want : scp == "" ? "ten seconds' rest and a bandage" : "a closed door between them, a moment sooner";
    static string Ending(string scp) => Want.TryGetValue(scp.Split('-')[0] == "049" && scp.Contains("-2") ? "049-2" : scp.Split('-')[0], out var w) ? w.end : scp == "" ? "Nothing in particular ended it. It had been bleeding for some time." : $"What had been one room's trouble was everybody's by the spring. They had called it SCP-{scp}, as if that would help.";
    static string Short(Entry e) => $"All that was wanted was {Wanted(e.Scp)}.";
    string Page()
    {
        var e = _last ?? _log.LastOrDefault(); string next = ""; if (Nearest(Player.GlobalPosition, 9999) is { } n) { float d = Loose().Where(x => x.n == n).Min(x => x.at.DistanceTo(Player.GlobalPosition)); next = $"\n\n(Below, in ink that is still wet:)\n\nThe next one begins with SCP-{n}, which is {(d < 15 ? "very near" : d < 40 ? "not far" : "some way off")}, and loose. What was wanted was {Wanted(n)}. There was time. There was, when this was written, still time."; }
        if (e == null) return "The last page is blank, except for a number at the bottom.\n\nThe page before it is about a volcano.\n\nYou have the impression of somebody waiting, with a pen, and being quite patient about it." + next;
        string who = $"a man in orange, with the number {PlayerController.DNumber} on his chest"; string thing = e.Scp == "" ? "his own wounds" : "SCP-" + e.Scp;
        return e.Dead ? $"...and at {e.When}, in {e.Room}, {who} died of {(e.Scp == "" ? "his wounds" : thing)}.\n\nIt wasn't remarked on. He had been the only one still walking toward the thing instead of away from it, though he hadn't known that, and neither did anybody else.\n\nAll that was wanted was {Wanted(e.Scp)}.\n\n{Ending(e.Scp)}\n\nThe last human being died on a Tuesday.\n\n(You know that this happened. You remember it. You're also standing here.)" + next
            : $"...at {e.When}, in {e.Room}, {who} came {e.How} {thing}, and lived.\n\nHere the entry has been struck through, with a ruler, and written out again:\n\n...and did not live. {Ending(e.Scp)}\n\nAnd again struck through.\n\nAll that was wanted was {Wanted(e.Scp)}. On this occasion it was there. The writer would like it understood that this was not usual." + (_log.Count > 1 ? $"\n\n(Entries of this kind so far: {_log.Count}. The others are on the pages before. You don't turn back.)" : "") + next;
    }
    void Read() { if (_gone >= 0) return; Sfx.Play2D(Player, "SFX\\Interact\\PickItem0.ogg", 0.5f); A.Ui.ShowDocument("THE LAST PAGE", Page()); }
    void Print()
    {
        if (_gone >= 0) return; if (_printed >= Pages) { Say("The printer wants paper. There is a form for paper.", 4); return; } if (Inv.FreeSlot() < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; } _printed++; string n = $"Page from SCP-152 ({_printed})"; AnnexItems.DocText[n] = "(photocopy)\n\n" + Page(); Sound(AnnexMesh.AssetPath("printer152.wav"), Copier + Vector3.Up * 0.7f, 9); Inv.PickItem(Item(n, "adoc", Copier + new Vector3(0, 0.85f, -0.3f))); Say("You hold the book open under the lid. The light goes past. It copies perfectly, which Dr. Jansen finds the worst thing about it.", 6);
    }
    void Write(Entry e)
    {
        _log.Add(e); if (_log.Count > 12) _log.RemoveAt(0); _last = null; _quiet = 45; _gone = 0; if (Log) GD.Print($"[152] entry: {e.How} {e.Scp} in {e.Room}"); if (Players.All.Any(p => InsideLocal(L(p.GlobalPosition)))) SayNear(W(Desk + Vector3.Up), "For exactly one second there's no book on the desk. Then there is. It's a little thicker.", 6);
    }
    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return; if (_gone >= 0) { _gone += dt; _book.Visible = _gone > 1; if (_gone > 1) _gone = -1; } _quiet = Mathf.Max(0, _quiet - dt); if ((_watch -= dt) > 0 || _quiet > 0) return; _watch = 0.4f; var p = Players.Local ?? Player; if (p.KillTimer < 0) return;
        // what was near enough to have done it
        string? n = Nearest(p.GlobalPosition, 3.2f); if (n != null && AnnexWorldClear(p, n)) Write(new Entry { Scp = n, How = "within arm's reach of", Room = Where(p), When = Clock() }); else if (p.Injuries < 1.5f && p.Bloodloss < 30) _low = false; else if (!_low && (p.Injuries > 2.6f || p.Bloodloss > 65)) { _low = true; Write(new Entry { Scp = Nearest(p.GlobalPosition, 14) ?? "", How = "to within a minute of his death by", Room = Where(p), When = Clock() }); }
    }
    bool AnnexWorldClear(PlayerController p, string n) { foreach (var (k, at) in Loose()) if (k == n && at.DistanceTo(p.GlobalPosition) < 3.3f && AnnexWorld.Clear(A, p.GlobalPosition + Vector3.Up * 0.2f, at + Vector3.Up * 0.5f)) return true; return false; }

    public override void SaveLive(Dictionary<string, string> into) { into["Annex152.s"] = _printed + "\n" + string.Join("\n", _log.Select(e => $"{e.Scp}\t{e.How}\t{e.Room}\t{e.When}")); for (int i = 1; i <= _printed; i++) into["Annex152.p" + i] = AnnexItems.DocText[$"Page from SCP-152 ({i})"]; }
    public override void LoadLive(Dictionary<string, string> from) { if (!from.TryGetValue("Annex152.s", out var s)) return; var l = s.Split('\n'); int.TryParse(l[0], out _printed); _log.Clear(); foreach (var x in l.Skip(1)) if (x.Split('\t') is { Length: 4 } p) _log.Add(new Entry { Scp = p[0], How = p[1], Room = p[2], When = p[3] }); for (int i = 1; i <= _printed; i++) if (from.TryGetValue("Annex152.p" + i, out var t)) AnnexItems.DocText[$"Page from SCP-152 ({i})"] = t; }
    public override string Describe() => $"entries {_log.Count} [{string.Join("; ", _log.Select(e => $"{e.Scp} {e.How} ({e.Room})"))}] last death {_last?.Scp ?? "-"} printed {_printed} loose {string.Join(",", Loose().Select(x => x.n).Distinct())} visible {_book.Visible}";
    int _tst; public override int StepTest => 26;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 152 {arg}: {s}"); _tst++; if (_tst == 1) Player.Teleport(W(Desk + new Vector3(0.7f, 0.7f, -1.0f)), Mathf.DegToRad(RootYawDeg + 180));
        switch (arg)
        {
            case "state": if (_tst == 4) P(Describe()); break;
            case "near": if (_tst == 2) Player.Injuries = 2.8f; if (_tst == 6) { P(Describe()); P(A.PressAt(W(Desk + new Vector3(0, 0.84f, -0.02f)))); P(Page().Replace("\n", " / ")); } if (_tst == 8) { Player.Teleport(W(Copier + new Vector3(0, 0.7f, -1.2f)), Mathf.DegToRad(RootYawDeg + 180)); } if (_tst == 10) { P(A.PressAt(W(Copier + new Vector3(0, 0.8f, -0.2f)))); P(Describe() + $" has {Inv.Slots.Any(i => i?.Data.Name.StartsWith("Page from") == true)}"); } break;
            case "death": if (_tst == 2) { Player.Kill("Subject D-9341 was found with a broken neck. SCP-173 has been returned to its chamber."); P(Player.DeathMsg.Replace("\n", " / ")); ReadDeath(); P(Page().Replace("\n", " / ")); ForgetDeath(); } break;
            case "all": if (_tst == 2) foreach (var k in Want.Keys) { _last = new Entry { Scp = k, Dead = true, Room = "the halls", When = "03:00" }; P(k + ": " + Short(_last)); } break;
        }
    }

    const string DocText = @"Item #: SCP-152

Object Class: Safe

Special Containment Procedures: SCP-152 is kept in the reading room. The reading room has one ceiling lamp, one camera, one scanner-printer, one office chair and one desk. When nobody is using it the book is to lie open at the last page, so that anything new will be noticed.

Staff near the reading room are asked to be quiet. This is a courtesy.

Description: SCP-152 is a large book in leather. It's about the end of the world. The first entry is for the year 6000 BC, when the Sun went out. The last is recent.

Each entry describes how the human race came to an end, and goes on until the last person is dead. They're accurate up to the point at which they're not. As a rule one small thing went differently: a door, a letter, a man who had overslept.

The writing can't be altered. Nothing touches the page. It reads in whichever way the reader would have put it.

It's not known who writes it. New entries appear at the end, at no particular time. A good many of them are about us.

Dr. Jansen has suggested that all staff read the last fifty pages. O5 has asked Dr. Jansen to consider what that would do to morale.";

    const string Incident = @"INCIDENT REPORT 152-05

The guard on camera duty saw that the book wasn't on the desk. She reached for the telephone. The book was on the desk.

There was a new entry.

A scale, an alarm and a high-speed camera were set up. The book is absent for one second, exactly, each time.

It isn't being written in. It's being replaced. What we have is always the latest edition.

Dr. Jansen would like to know who's reading the others.

(In pencil:) I looked myself up. Don't do that. It isn't upsetting, it's just very SHORT.";
}
