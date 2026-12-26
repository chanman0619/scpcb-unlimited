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
/// SCP-139 "All Eyes on Lucian" (Nagiros). User-approved card 2026-12-22. Entrance Zone, Level 4. A room to read in, and nothing else: an
/// office kept as it was in 1978, a terminal with three files, a map of lines with one place circled, a letter, a cracked wall with small
/// round holes in it. No effects. Researcher Saxe goes by ze/hir.
/// </summary>
public sealed class Scp139 : AnnexModule
{
    public override string Number => "139";
    public override string Title => "All Eyes on Lucian";
    public override string Zone => "EZ";
    public override string ObjectClass => "Eparch";
    public override float Width => 8.6f;
    public override float Depth => 9f;
    public override int EntranceKey => 4;   // Level 4/139
    const float H = 2.9f; static readonly Vector3 Desk = new(0.9f, 0, 6.2f); int _read;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.35f, -0.05f, 4.2f), new Vector3(-2.4f, 1.35f, 9f));
    public override float? PhotoFov => 52;

    public override void Build()
    {
        float hw = Width / 2; var wood = AnnexKit.Mat("wood.jpg", new Color(0.72f, 0.6f, 0.48f)); var paper = AnnexKit.Mat("whitewall.jpg", new Color(0.78f, 0.7f, 0.52f));
        Shell(AnnexKit.Mat("carpet.jpg", new Color(0.62f, 0.5f, 0.36f)), paper, AnnexKit.Mat("ceiling.jpg"), H); Kit.Light(new Vector3(0, H - 0.15f, 2.3f), new Color(1f, 0.88f, 0.66f), 1.71f, 7.2f); Kit.Light(new Vector3(-1.2f, H - 0.15f, 6.6f), new Color(1f, 0.86f, 0.62f), 1.90f, 7.2f);
        // panelling to the waist, as it was
        foreach (int s in new[] { -1, 1 }) { Kit.Box(new Vector3(s * (hw - 0.012f), 0.55f, Depth / 2), new Vector3(0.022f, 0.9f, Depth - 0.06f), wood, 1f, false); Kit.Box(new Vector3(s * (hw - 0.02f), 1.02f, Depth / 2), new Vector3(0.038f, 0.05f, Depth - 0.07f), wood, 1f, false); }
        Model("desk", Desk, 0, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", Desk + new Vector3(-0.1f, 0, -0.95f), 175, 1f, true); Model("terminal139", Desk + new Vector3(-0.25f, 0.775f, 0.1f), 0); ClickBox(Desk + new Vector3(-0.25f, 1.0f, 0), new Vector3(0.26f, 0.22f, 0.3f), 2f, Terminal);
        Turn(Doc("Letter to Dr. Vance", Letter, Desk + new Vector3(0.45f, 0.79f, -0.05f)), -175); Turn(Doc("Document SCP-139", DocText, new Vector3(3.5f, 0.79f, 1.6f)), -86); Model("desk", new Vector3(3.55f, 0, 1.6f), 90, true);
        WallMount(Model("leymap139", new Vector3(hw - 0.004f, 1.72f, 4.9f), 90), "139 map"); Click(new Vector3(hw - 0.15f, 1.7f, 4.9f), 2.3f, () => Say("Lines ruled in red across the country, and dots where they meet. One dot in the desert has been circled in pencil, so often that the paper has worn through.", 8));
        // the wall the office was cut round: it came from Tucson with the rest
        Kit.Box(new Vector3(-2.3f, H / 2, Depth - 0.05f), new Vector3(3.2f, H - 0.006f, 0.1f), AnnexKit.Mat("concretewall.jpg", new Color(0.86f, 0.8f, 0.7f)), 1f, false); Model("crack139", new Vector3(-2.3f, 1.35f, Depth - 0.1f), 0); foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(-2.3f + s * 1.62f, H / 2, Depth - 0.055f), new Vector3(0.05f, H - 0.008f, 0.12f), AnnexModels12.Dark, 1f, false);
        ClickBox(new Vector3(-2.3f, 1.35f, Depth - 0.12f), new Vector3(1.1f, 0.8f, 0.1f), 2.2f, () => { if (_holes++ == 0) Say("Small round holes along the crack, each about as wide as a pupil. You put your eye to one. Dark. You had been quite sure it would be warm.", 8); else Say("Dark. You straighten up. You'd rather not have your back to it, but there's the rest of the room to read.", 6); });
        WallMount(Kit.Plate("LEVEL 4/139\nNOTHING IN THIS ROOM IS DANGEROUS.\nTHAT IS WHY IT IS THIS ROOM.", new Vector3(-1.75f, 1.75f, WallT + 0.004f), 0, 0.8f, AnnexPlates.Style.Steel), "139 plate"); WallMount(Model("clock142", new Vector3(1.6f, 2.2f, WallT + 0.004f), 180), "139 clock");
        Model("shelves141", new Vector3(-hw + 0.24f, 0, 3.0f), -90, true); Model("shelves141", new Vector3(-hw + 0.24f, 0, 4.55f), -90, true); Model("sofa142", new Vector3(2.9f, 0, 7.9f), 45, true); Tree139();
    }
    int _holes;
    void Tree139() { var pot = AnnexMesh.Solid(new Color(0.5f, 0.28f, 0.18f), 0.95f); AnnexMesh.Cyl(Root, new Vector3(-0.1f, 0.17f, 8.55f), 0.13f, 0.34f, pot, null, 28, 0.17f); var g = AnnexMesh.Solid(new Color(0.35f, 0.33f, 0.2f), 1f); for (int i = 0; i < 9; i++) { float a = i * 0.7f; AnnexMesh.Tube(Root, new[] { new Vector3(-0.1f, 0.33f, 8.55f), new Vector3(-0.1f + Mathf.Cos(a) * 0.12f, 0.8f, 8.55f + Mathf.Sin(a) * 0.12f), new Vector3(-0.1f + Mathf.Cos(a) * 0.3f, 0.7f - i % 3 * 0.1f, 8.55f + Mathf.Sin(a) * 0.3f) }, t => 0.008f - 0.006f * t, g, 12, 6); } Kit.Collider(new Vector3(-0.1f, 0.4f, 8.55f), new Vector3(0.3f, 0.8f, 0.3f)); }

    void Terminal() => A.Ui.ShowDialog("TERMINAL 139", "LEVEL 4/139 ACCEPTED.\n3 FILES ON THIS MACHINE.", new[] { "1. SURVEY, 1978", "2. INTERVIEW, SAXE", "3. LAST LOG", "(Step away.)" }, i => { if (i is < 0 or > 2) return; _read |= 1 << i; A.Ui.ShowDocument(new[] { "SURVEY, 1978", "INTERVIEW, SAXE", "LAST LOG" }[i], new[] { File1, File2, File3 }[i]); if (_read == 7) Say("That's all of it. You feel no wiser, and somewhat more looked at.", 6); });

    public override void SaveLive(Dictionary<string, string> into) => into["Annex139.s"] = _read.ToString();
    public override void LoadLive(Dictionary<string, string> from) { if (from.TryGetValue("Annex139.s", out var s) && int.TryParse(s, out int r)) _read = r; }
    public override string Describe() => $"files read {_read} holes {_holes} sanity {Player.Sanity:0} injuries {Player.Injuries:0.0}";
    int _tst; public override int StepTest => 14;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 139 {arg}: {s}"); _tst++; if (arg != "read") return;
        if (_tst == 1) Player.Teleport(W(Desk + new Vector3(-0.3f, 0.7f, -1.1f)), Mathf.DegToRad(RootYawDeg + 180)); if (_tst == 2) P(A.PressAt(W(Desk + new Vector3(-0.25f, 1.0f, 0)))); if (_tst == 4) A.Ui.CloseDialog(); if (_tst == 6) P(A.PressAt(W(new Vector3(-2.3f, 1.35f, Depth - 0.12f)))); if (_tst == 12) P(Describe());
    }

    const string DocText = @"Item #: SCP-139

Object Class: Eparch

Clearance: Level 4/139

Special Containment Procedures: SCP-139 isn't here. What is here is the office of the people who studied it, moved in one piece, wall and all, and what they wrote down.

Nothing in this room does anything. It has been tested for that more often than anything else on this site.

Description: SCP-139 is a place where a number of straight lines meet. It lies under the desert, outside Tucson. The lines have been drawn by many people who never met, and they agree.

Something there looks back.

It is asked that those who read these files do so one at a time, sitting down, and that they do not try to work out how many eyes.";

    const string File1 = @"SURVEY, 1978

The lines have been checked against the maps of six earlier surveys. They were all drawn by amateurs. They are all right.

Five meetings of three lines or more. At four of them there is a church, a mound, a stone, and a filling station.

At the fifth, near Tucson, there's nothing. No track, no birds. The party had lunch. Afterwards everybody found they had sat down in a circle, facing outward.

There was some discussion of why outward.

Recommend: a permanent office. Recommend: windows on one side only.";

    const string File2 = @"INTERVIEW, RESEARCHER SAXE

Q: When did you first feel watched?
SAXE: I didn't. That's what I keep telling people. I felt SEEN. It isn't the same thing. You can be watched by something that doesn't care.

Q: By whom?
SAXE: By Lucian.

Q: Who is Lucian?
SAXE: Whoever it's looking at.

Q: Is that you?
SAXE: Not yet. There's a queue.

(Researcher Saxe was offered leave. Ze thanked the panel, and asked if hir office could be kept as it was.)";

    const string File3 = @"LAST LOG

The crack in the north wall is four metres now. We filled it on Monday.

The holes are new. They're all the same size. Saxe measured hir own eye with the callipers and didn't tell us the result, only put the callipers away.

Nobody has been hurt. I want that written down. Nobody has been hurt and nobody is afraid. We're just all sitting on the same side of the table.

It's a very patient kind of attention. I have had less from people who loved me.

Moving the office on Thursday. The wall comes too. It was made quite clear that the wall comes too.";

    const string Letter = @"Dear Dr. Vance,

You asked in your last whether I regret it. I've thought about how to put this so that you will not send anybody.

All my life I've gone into rooms and had to explain myself. Here I go in, and it's been done. Everything I am has been taken in, at once, from every side, and nothing was asked.

You'll say that is what a thing would do that wanted to be let in. Perhaps. It has not asked for that either.

I have left the map up. The circle is not mine. It was there when we unrolled it.

Please go on calling me what you've always called me. It does.

    Saxe";
}
