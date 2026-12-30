using System;
using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-186 "To End All Wars" (djkaktus, after SCP-186 by Kalinin). User-approved card 2026-12-22 as a LORE ROOM ONLY: nothing in it does anything. No midnight,
/// no opening, no wire that moves. A gallery of what was left in Königsberg Forest in 1917, the letters and the journal of the two who took it there, and behind
/// a second door, chained, the thing one of them built afterwards to make up for it. The war is in the words and the sounds; there are no bodies.
/// </summary>
public sealed class Scp186 : AnnexModule
{
    public override string Number => "186";
    public override string Title => "To End All Wars";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 8.4f;
    public override float Depth => 15f;
    public override int EntranceKey => 5;

    const float H = 5.2f, Z1 = 7.6f; static readonly Vector3 Box = new(0, 0, 13.0f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (Box + new Vector3(-1.5f, -0.1f, -4.0f), Box + new Vector3(0.1f, 2.15f, 0)); public override float? PhotoFov => 58;
    float _t, _reel = -1, _creak = 25; int _line; AudioStreamPlayer3D? _front;

    public override void Build()
    {
        float hw = Width / 2; var con = AnnexKit.Mat("concretewall.jpg", new Color(0.95f, 0.95f, 0.92f)); var steel = AnnexKit.Mat("metalpanels.jpg", new Color(0.85f, 0.88f, 0.9f)); Shell(AnnexKit.Mat("concretefloor.jpg", new Color(0.95f, 0.92f, 0.9f)), con, AnnexKit.Mat("metalpanels.jpg", new Color(0.34f, 0.36f, 0.38f)), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, steel, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 3.3f, 1.7f, 1.05f, 2.3f, true), new AnnexKit.Hole(hw + 1.6f, 1.7f, 1.05f, 2.3f, true)); Door(new Vector3(0, 0, Z1), 0, 5);
        foreach (int s in new[] { -1, 1 }) foreach (float z in new[] { 2.2f, 5.4f }) Kit.Light(new Vector3(s * 2.2f, H - 0.12f, z), new Color(1f, 0.88f, 0.7f), 8.5f, 8.5f, true, s < 0); foreach (int s in new[] { -1, 1 }) Kit.Light(new Vector3(s * 1.7f, H - 0.12f, 10.4f), new Color(0.86f, 0.92f, 1f), 12f, 10f);
        // the gallery: four cases, two down each side
        int i = 0; foreach (var (z, s, plate, text) in new[]
        {
            (2.2f, -1, "SCP-186-C\nTRENCH WIRE", "A drum of trench wire, and the loose end of it. It used to go looking for things to go round. It was slow. The card says that being slow was the point."),
            (5.2f, -1, "SCP-186-C\nTWO GASES", "One of these made it so that you felt everything. The other made it so that you didn't die. The card says they were meant to be used on their own."),
            (2.2f, 1, "SCP-186-C\nGRENADES, INCENDIARY", "A crate for six, with a gap in it. The fire in the red tin left the nerves alone. Somebody at a desk must have asked for that."),
            (5.2f, 1, "SCP-186-C\nQUIET SHELL", "A shell with no charge in it. They came over without a sound, and landed without a sound, and after that the men who'd been underneath never heard anything else but guns."),
        })
        {
            float yaw = s < 0 ? -90 : 90; Model("case186" + (char)('a' + i), new Vector3(s * (hw - 0.004f), 0, z), yaw); Kit.Collider(new Vector3(s * (hw - 0.33f), 0.7f, z), new Vector3(0.66f, 1.4f, 1.3f)); WallMount(Kit.Plate(plate, new Vector3(s * (hw - 0.014f), 1.72f, z), s < 0 ? 90 : -90, 0.72f, AnnexPlates.Style.Steel), "186 case " + i); string tx = text; ClickBox(new Vector3(s * (hw - 0.4f), 1.12f, z), new Vector3(0.3f, 0.26f, 0.6f), 2.4f, () => Say(tx, 9)); i++;
        }
        WallMount(Model("map186", new Vector3(-2.5f, 1.75f, WallT + 0.004f), 180), "186 map"); ClickBox(new Vector3(-2.5f, 1.75f, WallT + 0.05f), new Vector3(0.85f, 0.6f, 0.05f), 2.6f, () => Say("Two lines with a wood in between. The black rings are where people stopped sending messages. Five hundred on one side; nobody ever counted the other.", 8));
        foreach (var (n, x, y, w, h, t) in new[] { ("photo186a", 1.75f, 1.75f, 0.42f, 0.56f, "Mátyás Nemeş, military attaché. The glass is fine. It's the photograph that's gone, just where his face was."), ("photo186b", 2.45f, 1.75f, 0.42f, 0.56f, "\"Only known image of Dr. Jean Durand.\" It might be anybody."), ("photo186c", 3.1f, 1.7f, 0.3f, 0.4f, "A young woman. It was in the coat of a man who had written to somebody called Anya. Nobody knows that it's her.") }) { WallMount(Model(n, new Vector3(x, y, WallT + 0.004f), 180), "186 " + n); string tx = t; ClickBox(new Vector3(x, y, WallT + 0.05f), new Vector3(w / 2, h / 2, 0.05f), 2.4f, () => Say(tx, 7)); }
        // the reading desk, down the middle, and the cylinder machine
        Model("table185", new Vector3(0, 0, 3.7f), 0); Kit.Collider(new Vector3(0, 0.3875f, 3.7f), new Vector3(1.5f, 0.775f, 0.8f)); foreach (var (t, b, x, z, a) in new[] { ("Document SCP-186", DocText, -0.5f, 3.62f, 4f), ("Nemes-Durand Letters", Letters, -0.17f, 3.78f, -8f), ("Journal of J. Durand", Journal, 0.18f, 3.6f, 6f), ("Letter to Anya", Anya, 0.52f, 3.76f, -5f) }) Turn(Doc(t, b, new Vector3(x, 0.79f, z)), a);
        Model("player186", new Vector3(3.4f, 0, Z1 - WallT / 2 - 0.34f), 0); Kit.Collider(new Vector3(3.4f, 0.55f, Z1 - WallT / 2 - 0.34f), new Vector3(0.56f, 1.1f, 0.48f)); ClickBox(new Vector3(3.4f, 1.05f, Z1 - WallT / 2 - 0.36f), new Vector3(0.28f, 0.22f, 0.24f), 2.4f, Wind); WallMount(Kit.Plate("LEVEL 5/186 ONLY\nNOBODY TOUCHES THE CHAINS.\nNO X-RAYS.  NO CLOCKS.", new Vector3(0, 2.85f, Z1 - WallT / 2 - 0.014f), 180, 1.3f, AnnexPlates.Style.Danger), "186 no clocks");
        // the vault
        Model("coffin186", Box, 0); Kit.Collider(Box + new Vector3(0, 2.1f, 0.55f), new Vector3(2.0f, 4.2f, 1.4f)); Kit.Collider(Box + new Vector3(0, 0.15f, 0.2f), new Vector3(2.1f, 0.3f, 1.4f)); Model("rail186", Box + new Vector3(0, 0, -1.5f), 0); Kit.Collider(Box + new Vector3(0, 0.5f, -1.5f), new Vector3(2.5f, 1.0f, 0.08f));
        ClickBox(Box + new Vector3(-0.2f, 2.15f, -0.02f), new Vector3(0.3f, 0.2f, 0.25f), 3.4f, () => Say("\"Ouvrir à minuit.\" Open at midnight. It's signed, like a present.", 6)); ClickBox(Box + new Vector3(0.6f, 1.75f, -0.05f), new Vector3(0.24f, 0.9f, 0.25f), 3.4f, Gap); ClickBox(Box + new Vector3(-0.44f, 1.2f, -0.08f), new Vector3(0.2f, 0.25f, 0.2f), 3.4f, () => Say("The chain is newer than the box. There was an older one on it when it was found, with a Foundation tag on, from a department that nobody will talk about.", 8));
        WallMount(Kit.Plate("SCP-186-A\nFOUND: TISZAVÁR, HUNGARY, 1988", new Vector3(-hw + 0.014f, 1.7f, 11.2f), 90, 0.95f, AnnexPlates.Style.Steel), "186 found"); Loop(AnnexMesh.AssetPath("hum163.wav"), Box + new Vector3(0, 2, 0), 6, -14);
    }
    int _look;
    void Gap() => Say(new[] { "The lid has split down one side. Gears, copper pipe, a row of little glass bottles with something in them. None of it's moving.", "There's a bellows, folded. It's a machine for breathing in, once.", "It isn't a weapon. That's what he said about it. You find you've looked at your wrist, to see what time it is." }[_look++ % 3], 7);
    static readonly string[] Reel = { "(Guns. They're a long way off, and there are a lot of them.)", "(Somebody close to the machine is whistling. He stops, and says something in Russian, and somebody laughs.)", "(The guns stop, all at once. He doesn't start whistling again.)", "(On the label, in pencil: \"Pregel, 31 July. The last ordinary evening.\")" };
    void Wind() { if (_reel >= 0) { Stop(); return; } _reel = 0; _line = 0; Fx("reel", 1); Say("You wind the handle, and let the needle down.", 3); }
    void Stop() { _reel = -1; Fx("reel", 0); }
    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if ((_creak -= dt) < 0) { _creak = Rnd(30, 70); Fx("creak", Rnd(0, 2.99f)); } if (_reel < 0) return; _reel += dt; if (_line < Reel.Length && _reel > 4 + _line * 7) SayNear(W(new Vector3(3.4f, 1, 7)), Reel[_line++], 6.5f); if (_reel > 34) Stop();
    }
    public override void PlayFx(string fx, float[] a)
    {
        if (fx == "creak") Sfx.Play3D(Root, AnnexMesh.AssetPath($"ropecreak144_{(int)a[0]}.wav"), 5, 0.35f); if (fx != "reel") return;
        if (_front != null && GodotObject.IsInstanceValid(_front)) _front.QueueFree(); _front = a[0] > 0 ? Loop(AnnexMesh.AssetPath("front186.wav"), new Vector3(3.4f, 1.2f, Z1 - 0.5f), 5) : null;
    }
    public override string Describe() => $"reel {_reel:0.0} line {_line}";
    int _tst; public override int StepTest => 40;
    public override void Test(string arg)
    {
        _tst++; if (_tst == 1) Player.Teleport(W(arg == "vault" ? new Vector3(0, 0.05f, 10.6f) : new Vector3(2.6f, 0.05f, 6.2f)), Root.GlobalRotation.Y + Mathf.Pi); if (arg == "reel" && _tst == 2) Wind(); if (arg == "vault" && _tst % 6 == 2) Gap(); GD.Print($"[cross] 186 {arg}: {Describe()} | {Messages.Text}");
    }

    const string DocText = "Item #: SCP-186\n\nObject Class: Euclid\n\nClearance: Level 5/186\n\nSpecial Containment Procedures: SCP-186-A is kept chained, in a deep vault, and watched at all times. Any change in it is reported to the site supervisor at once. It is not to be X-rayed. Attempts to do so have nearly started it.\n\nSCP-186-B is closed to the public (unexploded shells) and patrolled along its edge. Patrols don't go in.\n\n843 examples of SCP-186-C are held. The ones in the gallery have been made safe. They are here so that whoever has the key to the second door has to walk past them first.\n\nDescription: SCP-186-A is an oak coffin 3.9 metres tall with a machine in it. When it is running, everybody near it sees something, screams once, and does not speak to anyone again. Around 7% die. The longer it runs, the further it reaches.\n\nSCP-186-B is the site of a battle which is in nobody's records: a forest about 90 kilometres north-east of Königsberg, in July and August of 1917. Things still happen there.\n\nSCP-186-C is what was used in it.\n\nBoth sides were supplied by the same two men.\n\nFound: a disused warehouse in Tiszavár, Hungary, 1988. A town of three and a half thousand, and nearly half of them lived within five kilometres of it.";
    const string Letters = "From the von Hohenberg estate. Translated; shortened.\n\n11 October 1916. NEMEŞ to DURAND\nDoctor, they will go on like this until there's nobody to go on. Give one side a thing so terrible that the other must stop. One blow, and then quiet. Isn't that a kindness?\n\n17 October 1916. DURAND to NEMEŞ\nPeople who are only afraid will wait until they aren't. I don't want them to be afraid of fighting. I want it to be a thing that can't be thought.\n\n4 May 1917. NEMEŞ to DURAND\nThen let it be seen. A small demonstration, in some wood that nobody needs, and you and I to watch it, one from each side.\n\n9 September 1917. NEMEŞ to DURAND\nIt was everything we said it would be. The General has asked how soon he can have more.\n\n23 October 1917. DURAND to NEMEŞ\nHe asked for MORE?\n\nBurn the drawings. Burn anything you've had copied. If he sends to you again, refuse him, and if he won't be refused, then you know what we made and where it's kept.\n\nI thought they'd stop. I stood there and waited for them to stop.";
    const string Journal = "J. DURAND. Translated; most pages are missing.\n\n25 December 1921\nThe bells have been going all day. I find that I count them. I've been asking myself which of us was the worse, he who wanted to see it or I who could have said no, and I have run out of ways for it to be him.\n\nThere's one more thing I could make.\n\n17 September 1922\nThey talk about it now as if it had been weather. Those who were there won't say, and those who weren't there make speeches. It isn't wickedness. It's only that they're able to look away.\n\nSo: that. That's what has to be taken out.\n\n2 February 1924\nIt's finished. It doesn't hurt anyone. It has no blade in it and no gas. It only shows them, all of it, from the inside: the last minute of every one of them. After that I don't see how anybody could lift a hand to anybody.\n\nCompassion, by force, if they won't have it any other way.\n\nI can't close the last circuit. I have tried on eleven nights. I've put a plate on the front for whoever is braver.";
    const string Anya = "August 1917, by the Pregel\n(Translated from the Russian. Never posted.)\n\nAnya,\n\nDon't be cross about the writing, my hands aren't right.\n\nThere are new things here. I won't tell you what they do. There's a man who comes at night to look at them working, a doctor, with a notebook. Kolya says that he's only shaped like a man. I saw his face, and he was crying, and he went on writing it down.\n\nI breathed some of it. I'm not ill. I'm changing, and I don't think it's going to stop, and I don't think that it's going to finish either.\n\nSo listen, this is the important part. If something comes to the house, and it has my coat, and it knows your name, don't open the door. I'll have told it your name. I can't help thinking it.\n\nDo you remember the birch behind your mother's? I should like it to be there. If there's nothing to put there, then put this.\n\nI could hear the guns this morning, and a lark as well.\n\nMisha";
}
